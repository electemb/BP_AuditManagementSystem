# Higg FEM Audit Management System: Application Architecture

Status: Proposed, v0.1 (2026-12-26)
Source: [Higg-FEM-Audit-Management-System-SRS.pdf](Higg-FEM-Audit-Management-System-SRS.pdf) v1.0 (Draft)
Stack: ASP.NET Core Web API (.NET 10 LTS) · Next.js (App Router, SSR) · PostgreSQL

---

## 1. What shapes this design

Most of the SRS is ordinary line-of-business CRUD. The design is driven by these requirements:

| # | Driver | SRS refs | Architectural consequence |
|---|--------|----------|---------------------------|
| 1 | **Secret audit dates.** Unannounced dates must never reach the client, Sales, emails or the portal. Semi-announced audits disclose only the window. | FR-SCH-03/04, NFR-SEC-05, §3.12, AC 2–3 | The exact date is stored apart from the rest of the audit. It is read through a single guarded path, and every outbound message passes through a disclosure guard. |
| 2 | **Server-side RBAC with ownership and field-level rules** | §2.4, NFR-SEC-01, NFR-SEC-05 | Permission policies plus resource checks ("own audits", "owning Sales user"). Responses are shaped per role, not just filtered in the UI. |
| 3 | **Strict workflow gates.** Payment unlocks scheduling, a High research finding needs a Reviewer, and the reviewer cannot be the auditor. | FR-FIN-03, FR-RES-03, FR-REV-03, AC 1, 6 | Each aggregate has an explicit state machine with guard conditions, enforced in the domain layer. |
| 4 | **Offline auditor app.** GPS, camera, original capture times, and 500 photos syncing in the background. | FR-VIS-06, FR-AUD-05, NFR-PER-02/04 | The API exposes a sync-first contract (audit package download plus an idempotent operation upload), with resumable media upload. |
| 5 | **PII, KYC and compliance.** Field encryption, KMS keys per region, signed 5-minute links, watermarking, consent, data subject requests (DSR) and retention. | NFR-PII-*, NFR-KYC-* | Envelope encryption, an object-storage pipeline with virus scan, a consent check before PII writes, and retention jobs. |
| 6 | **Per-client data region.** An EU client's data stays in the EU. | NFR-PII-07, NFR-BAK-05 | A regional "cell" deployment model. Build one cell first, but keep it cell-ready from day one. |
| 7 | **Tamper-evident trail.** Append-only for 7 years, with a hash per response. | §5.5 | An audit-log table that only accepts inserts, a hash chain, and response hashes on submit. |
| 8 | **More audit types later** | §1.2 | Audit type, questionnaire template, rate card and rules are data, not code. |

## 2. Architectural style: modular monolith

One deployable **.NET Web API**, split internally into **bounded-context modules**, each with its own PostgreSQL schema. With six roles, about 200 concurrent users and one team, microservices would add operational cost without benefit. The module boundaries keep the option to extract a module later, for example Commercial if the Electemb CRM ends up owning it.

```mermaid
flowchart LR
  subgraph Clients
    W[Office web<br/>Next.js SSR]
    P[Client / Factory portal<br/>Next.js, token links]
    M[Auditor app<br/>.NET MAUI, offline]
  end
  subgraph Region cell [Region cell: India primary]
    BFF[Next.js server<br/>BFF + SSR]
    API[AMS Web API<br/>modular monolith]
    JOB[Worker<br/>jobs + outbox]
    PG[(PostgreSQL<br/>schema per module)]
    OBJ[(Object storage<br/>SSE-KMS)]
    KMS[[KMS / Key Vault]]
  end
  W --> BFF --> API
  P --> BFF
  M -->|OAuth2 + sync API| API
  API --> PG
  API --> OBJ
  API --> KMS
  JOB --> PG
  JOB --> EXT[Email · WhatsApp · Push · e-sign · GST IRP · Maps · Electemb CRM]
  PG -. async replica .-> PG2[(Secondary region replica)]
  OBJ -. CRR .-> OBJ2[(Secondary region storage)]
```

### 2.1 Modules

| Module (schema) | Owns | SRS |
|---|---|---|
| `identity` | Users, roles, permissions, 2FA, devices, sessions, portal access tokens | NFR-SEC-02/03 |
| `clients` | Client (facility), contacts, brand/paying party, KYC documents | FR-ENR-02..04, 06, 08 |
| `consent` | Consent records, privacy notice versions, DSR requests, retention policies | FR-ENR-05, NFR-PII-* |
| `enrollment` | Enrollment and its lifecycle | FR-ENR-01, 07 |
| `research` | Checklist items, risk rating, Go / No-go decision | FR-RES-* |
| `commercial` | Rate cards, quotation revisions, discount approval, agreement templates, e-sign | FR-QT-* |
| `billing` | Proforma, payments, credit exceptions, tax invoice (GST/IRN), credit notes, ageing | FR-FIN-* |
| `scheduling` | Audit (header), communication type, window, **restricted schedule**, auditor profiles, calendar, allocation, rotation | FR-SCH-* |
| `questionnaire` | Templates, versions, sections, questions, rules (builder) | FR-QB-* |
| `execution` | Visits, check-in/out, meetings, attendees, travel, responses, evidence, sync | FR-VIS-*, FR-AUD-* |
| `findings` | NCs, CAPs, CAP verification | FR-NC-*, FR-CAP-* |
| `review` | Review comments, decisions, report and evidence pack generation, release, Worldly reference | FR-REV-* |
| `notifications` | Templates, channels, disclosure guard, in-app inbox, outbox dispatch | §3.12 |
| `auditlog` | Append-only activity log, KYC access log | §5.5, NFR-KYC-05 |
| `reporting` | Read models and dashboards (SQL views / materialised views) | §6.2 |
| `shared` | Numbering sequences, masters (countries, currencies, tax rates), settings | §4.3 |

**Module rules** (enforced by architecture tests):
- A module exposes only its `Contracts` project: commands, queries, integration events and DTOs.
- A module never queries another module's tables. Each one has its own EF Core `DbContext` scoped to its own schema.
- Cross-module side effects travel as **integration events through the transactional outbox**, for example `PaymentReceived` → Scheduling moves the audit to *Ready to schedule*.
- Cross-module reads use the other module's query contract, or a read model in `reporting`.

## 3. Backend (.NET Web API)

### 3.1 Solution layout

```
src/
  Ams.Api/                      # Host: ASP.NET Core, auth, middleware, OpenAPI, endpoint registration
  Ams.Worker/                   # Host: background jobs, outbox dispatcher (same code, separate process)
  BuildingBlocks/
    Ams.SharedKernel/           # Entity, AggregateRoot, Result, DomainEvent, StronglyTypedId
    Ams.Infrastructure.Common/  # EF conventions, outbox, encryption, audit interceptor, storage, numbering
  Modules/
    Enrollment/
      Ams.Enrollment.Domain/        # Aggregates, state machines, invariants (no EF / ASP.NET refs)
      Ams.Enrollment.Application/   # Command/query handlers, validators, authorization requirements
      Ams.Enrollment.Infrastructure/# DbContext, EF config, migrations, adapters
      Ams.Enrollment.Contracts/     # Public DTOs, integration events, query interfaces
      Ams.Enrollment.Endpoints/     # Minimal API endpoint groups
    Research/ Commercial/ Billing/ Scheduling/ Questionnaire/ Execution/ Findings/ Review/ ...
  Shared/
    Ams.Audit.Engine/           # netstandard/net10: rule evaluation, scoring, completeness. Used by API AND MAUI app
    Ams.Sync.Contracts/         # Sync DTOs and operation types. Used by API AND MAUI app
tests/
  Ams.ArchitectureTests/        # NetArchTest: module boundaries, layer rules
  Ams.<Module>.UnitTests/
  Ams.IntegrationTests/         # WebApplicationFactory + Testcontainers PostgreSQL
  Ams.AcceptanceTests/          # SRS §6.3 acceptance criteria, one test per criterion
```

### 3.2 Key libraries

| Concern | Choice | Note |
|---|---|---|
| API | ASP.NET Core Minimal APIs + endpoint groups, built-in OpenAPI | The generated OpenAPI is the source for the TypeScript client |
| Data | EF Core + Npgsql; Dapper for heavy read/report queries | Snake-case naming, schema per module |
| CQRS dispatch | Small in-house dispatcher, or Wolverine | Avoid MediatR/AutoMapper, which now need commercial licences; use **Mapperly** (source-generated) for mapping |
| Validation | FluentValidation | |
| State machines | `Stateless` library inside aggregates | Guards in the domain, transitions emit domain events |
| Auth server | ASP.NET Core Identity + **OpenIddict** | Self-hosted OIDC: password, TOTP 2FA, Google/Microsoft SSO, refresh tokens for the device app |
| Jobs | Hangfire (PostgreSQL storage) in `Ams.Worker` | Reminders, expiry alerts, retention, report generation, outbox |
| PDF | QuestPDF (check licence tier) or headless Chromium HTML→PDF | Client-branded report (FR-REV-04) |
| Excel import | ClosedXML | FR-QB-07 |
| Rules | JsonLogic (`json-everything`) | Same rule JSON and the **same C# library** (`Ams.Audit.Engine`) evaluated offline in the MAUI app and on the server |
| Resilience | `Microsoft.Extensions.Http.Resilience` (Polly) | WhatsApp, e-sign, IRP, CRM calls |
| Observability | OpenTelemetry + Serilog with a PII-masking enricher | NFR-PII-09: no raw PII in logs |
| Testing | xUnit, Testcontainers, Verify, NetArchTest | |

### 3.3 Authorization model (NFR-SEC-01, §2.4)

Three layers, all on the server:

1. **Permissions:** the §2.4 matrix encoded as permission constants (`Enrollment.Create`, `Research.Approve`, `Schedule.ReadExactDate`, `Kyc.ViewUnmasked`…). Roles map to permissions in seed data that Admin can view but not loosen below the SRS baseline. Endpoints declare `.RequirePermission(...)`.
2. **Resource ownership:** `IAuthorizationHandler`s for "own audits" (auditor assigned), "owning Sales user", and Reviewer ≠ Auditor (FR-REV-03). They are evaluated in application handlers against the loaded aggregate.
3. **Field-level shaping:** query handlers project to **role-specific DTOs**. Example: `AuditSummaryForSales` has no `PlannedDate` property at all, rather than having it set to null. What a role must not see does not exist in the response type it receives.

PII masking (`98XXXXXX45`) happens in projection. Unmasked views go through an explicit `Reveal` endpoint that requires a reason and writes to the audit log (§2.4 note, NFR-KYC-05, AC 7).

### 3.4 Secret audit dates (drivers 1 and 2)

- `scheduling.audit` holds the communication type and the **window** (`window_start`, `window_end`), which can be disclosed for semi-announced audits.
- `scheduling.audit_schedule_restricted (audit_id, planned_date, …)` holds the **exact date**. Only `IRestrictedScheduleReader` reads it, and that reader checks `Schedule.ReadExactDate` plus assignment (Operations, the assigned auditor, and the Reviewer for semi-announced audits only).
- Defence in depth: a separate PostgreSQL role is the only one granted `SELECT` on that table. The general app connection cannot read it. Two connection strings, one used only by the reader.
- **Disclosure guard** in `notifications`: every message declares an audience (`Client`, `Sales`, `Internal`…) and the data it carries. Before check-in, the guard rejects any message for an unannounced audit addressed to the client or Sales, and rejects any client-facing message on a semi-announced audit that contains `planned_date`. Templates receive a typed model with no date field for these audiences.
- Unannounced audits are invisible in the client portal until `Visit.CheckedIn` (FR-SCH-04).
- Acceptance tests AC 2 and AC 3 assert this across email, WhatsApp, portal and API responses.

### 3.5 Workflow and state machines

Each lifecycle in SRS §4.2 is an aggregate with a `Stateless` machine:

| Aggregate | Notable guards |
|---|---|
| Enrollment | Submit requires consent recorded (FR-ENR-05) and no duplicate tax ID or Higg ID (FR-ENR-06) |
| ResearchCase | Decide `Go` requires every checklist item checked. Any High item requires a Reviewer approval first (FR-RES-03). No-go → event closes the enrollment and notifies Sales |
| Quotation | Created only after a Go decision (FR-QT-01). A discount above the limit → `PendingApproval`. Acceptance locks the revision (FR-QT-05) |
| Audit | `AwaitingPayment → ReadyToSchedule` only on `AdvanceSatisfied` or `CreditExceptionApproved` (FR-FIN-03, AC 1). `Scheduled` requires an accepted auditor. `Submitted` requires completeness (FR-AUD-04). `Approved` requires reviewer ≠ auditor |
| NC | Due date defaults from severity settings (FR-CAP-03). A Hangfire job moves it to `Overdue` |
| Consent | Withdrawal publishes `ConsentWithdrawn`, and processors for that purpose stop (AC 8) |

Transitions are exposed as **intent endpoints** (`POST /audits/{id}/submit`, `/approve`, `/return`), not generic `PATCH status`.

### 3.6 Auditor eligibility (FR-SCH-05/06, AC 4)

`EligibleAuditorsQuery` filters in SQL, then ranks:
qualified for the audit type with approval not expired → not on leave and no clashing audit or travel days → **no declared conflict** for the client → **rotation rule** (last audit of this client older than the Admin-set period) → ranked by distance from base (PostGIS `ST_Distance`) and language match.

### 3.7 Questionnaire engine (FR-QB-*, FR-AUD-*)

- The template is edited as normal tables (`template`, `section`, `question`, `option`, `rule`) for the builder UI.
- **Publish** freezes a version into an immutable `template_version.definition jsonb` snapshot with a content hash. An audit stores `template_version_id` and never moves (FR-QB-06, AC 10).
- Applicability and NC rules are **JsonLogic** expressions over `{ facility: {...}, answers: {...} }`. The device evaluates them offline. The server re-evaluates them on submit and is authoritative.
- `execution.response` holds one row per question: the self-assessment answer, the verified answer (`jsonb`), verification status, comment, evidence refs and `captured_at`. On submit, each response gets `sha256(canonical_json)` stored, with an audit-level hash of all response hashes, for tamper evidence (§5.5).
- Scoring (FR-AUD-06) is a pure function over the definition and responses. It lives in `Ams.Audit.Engine`, so the auditor app shows live progress and score with exactly the server's logic. The web needs scores only after submit, so it reads them from the API and no TypeScript copy is needed.

### 3.8 Offline sync contract (driver 4)

The API is designed for offline use. The client is the .NET MAUI auditor app (§4A); the same contract would also serve Sai Smart Audit if that is ever required.

- `GET /sync/audits` → list of assigned audits with ETags.
- `GET /sync/audits/{id}/package` → template snapshot, facility profile and GPS pin, self-assessment answers, existing responses and NCs, and the restricted date (the auditor is entitled to it).
- `POST /sync/audits/{id}/ops` → a batch of **client-generated operations**, each with a UUID, `type`, `payload`, `captured_at` (device time) and `device_id`. The server applies them **idempotently**: an op ID it has already seen is a no-op. Original capture times are kept (FR-VIS-06). One auditor writes each audit, so conflicts are rare. The rule is last-write-wins on `captured_at` per response. Ops arriving after the audit is submitted are rejected and reported back.
- **Media:** the device compresses to ≤1.5 MB with EXIF kept (NFR-PER-04). It requests a presigned **multipart / resumable** upload into a quarantine bucket, uploads in the background, then confirms. The server scans the file, extracts EXIF GPS and time, and links it as evidence.
- **Device binding and remote wipe** (NFR-SEC-03): the device registers a key pair at first login. Refresh tokens are bound to the device. Admin can revoke a device, and the next sync returns `410 Wiped`, which tells the app to erase its local store.

### 3.9 Files, KYC and encryption (NFR-KYC-*)

- **Upload:** presigned PUT to a `quarantine/` prefix, then a scan job (ClamAV container), then promotion to `kyc/` or `evidence/` with the type and size checked: PDF/JPG/PNG, ≤20 MB (NFR-KYC-06). Files never touch the API server disk.
- **At rest:** object storage SSE-KMS (AES-256) with **a key per region** (NFR-KYC-03).
- **Field-level encryption** (NFR-KYC-02): envelope encryption. A data key per region is wrapped by KMS and cached briefly in memory, and an EF Core value converter stores AES-GCM ciphertext with a key-version prefix. Searchable or unique encrypted fields (KYC doc number, bank account) also store an **HMAC blind index** for equality lookups and duplicate checks. Key rotation re-wraps data keys yearly. Re-encryption runs as a background job.
- **Download:** `POST /kyc/{id}/view` with a reason → audit log → a watermarked copy (user and time stamped on the PDF or image) is generated on the fly and streamed, or written to a short-lived object. A **5-minute** signed URL is returned (NFR-KYC-04).

### 3.10 Audit trail (§5.5)

- An EF Core `SaveChanges` interceptor writes one `auditlog.entry` per changed entity: actor, action, entity, before/after JSON (PII fields masked or encrypted), IP, correlation ID and time. It is written **in the same transaction**.
- Logins, exports and file views are logged explicitly.
- The table is **append-only**: the app DB role has `INSERT`/`SELECT` only, and a trigger blocks `UPDATE`/`DELETE`. Each row stores `prev_hash` and `hash` (a chain per partition), and a nightly job verifies the chain. Partitioned monthly; 7-year retention with cold partitions archived to object storage.

### 3.11 Notifications and integrations

- Domain or integration events → a **notification rule** (event → audience → channels, per §3.12) → **disclosure guard** → rendered template (per locale) → rows in the `outbox` → the Worker dispatches with retries.
- Channels: SMTP email, **WhatsApp Business Cloud API** (approved templates), push (FCM/APNs), and in-app (table + SignalR to the web).
- Integration adapters sit behind ports in Infrastructure: `ICrmGateway` (Electemb CRM), `IESignProvider`, `IEInvoiceProvider` (GST IRP via a GSP), `IGeocoder`, `IMessageChannel`. This keeps the open CRM question (D2) contained.

### 3.12 Numbering (§4.3)

`shared.number_sequence (doc_type, period_key, next_value)` is incremented with `SELECT … FOR UPDATE` inside the business transaction. It is gap-free for tax documents, as GST requires. Formats are configurable: `ENR-{yyyy}-{0000}`, `INV-{fy}-{000}` with FY `2026-27`, matching the Electemb CRM. Invoice numbering stays with whichever system issues invoices (D2).

## 4. Frontend (Next.js, SSR)

### 4.1 Shape

- **Next.js App Router** with React Server Components for list and detail pages. Data is fetched on the server from the API, which serves the 2-second target (NFR-PER-01) and keeps tokens off the browser.
- **BFF pattern:** the Next.js server holds the OIDC session in an encrypted **httpOnly cookie** (Auth.js or a custom OpenIddict client). The browser never sees access tokens. Mutations go through **Server Actions** or `/api` route handlers that forward to the .NET API with the bearer token. The 30-minute idle timeout (NFR-SEC-03) is enforced in middleware and by refresh-token sliding.
- **Typed API client** generated from the .NET OpenAPI document (`openapi-typescript` + `openapi-fetch`, or Orval). Regenerated in CI, and the build fails on drift.
- **Client-side interactivity** uses TanStack Query for interactive grids, calendars and the questionnaire builder.
- **UI:** Tailwind + shadcn/ui (Radix, accessible), themed with ElectEmb tokens (navy `#1B2B4B`, teal `#0DBFB0`, IBM Plex Sans). WCAG 2.1 AA, usable at 360 px (NFR-USE-01).
- **Forms:** react-hook-form + zod. Zod schemas are generated from OpenAPI where practical.
- **i18n:** `next-intl` from day one (English only at launch; Tamil, Hindi, Bengali and Vietnamese later). The API returns codes and enums; the UI translates them. Questionnaire text is stored per locale in the template.

### 4.2 Route areas

```
web/src/app/
  (auth)/login, 2fa, forgot-password
  (office)/                       # staff, role-aware navigation
    dashboard/
    enrollments/[id]/  research/  quotations/[id]/
    billing/proformas  invoices  payments  ageing/
    audits/[id]/  schedule/calendar  auditors/
    questionnaires/[templateId]/versions/[v]/builder
    reviews/[auditId]/
    findings/ (NCs, CAP verification)
    admin/ users roles settings rate-cards retention dsr audit-log
    reports/
  portal/[token]/                 # client / factory portal: no account, scoped token (FR-CAP-01)
    enrollment/  agreement/  caps/  reports/  consent/
  enroll/[linkToken]/             # public enrollment link (FR-ENR-01)
```

- **Portal access:** a random 256-bit token is stored **hashed**. It is scoped to one subject and set of purposes (CAP for audit X, report release Y), expires, can be revoked, and can require an email or WhatsApp OTP for sensitive actions. The portal UI must never render data the token's scope does not allow; the API enforces the same scope.
- Client branding applies only to client-facing outputs (portal, PDF report). The office UI stays ElectEmb (§2.6).

## 4A. Auditor app (.NET MAUI, separate project)

A cross-platform **.NET MAUI** app for Android 10+ and iOS 15+, in its own solution and release cycle (`mobile/`). It talks to the API only through the sync contract (§3.8). It is not used for office screens.

**Why MAUI here:** the team stays in one language, and the app **references the same C# assemblies as the server**: `Ams.Audit.Engine` (JsonLogic rules, scoring, completeness checks) and `Ams.Sync.Contracts`. Rules evaluated offline are the same code the server uses to validate on submit, so the two cannot drift.

| Concern | Approach |
|---|---|
| Structure | MVVM with `CommunityToolkit.Mvvm`, Shell navigation, `CommunityToolkit.Maui` |
| Local store | **SQLite** (`sqlite-net-pcl` or EF Core SQLite), encrypted with **SQLCipher**; the key is held in `SecureStorage` (Android Keystore / iOS Keychain) |
| Data held | Downloaded audit packages, responses, NCs, visit records, and a pending **operation queue** (UUIDv7 op IDs, `captured_at` from the device clock plus a server time offset recorded at last sync) |
| Questionnaire UI | Rendered from the template-version snapshot: one control per question type (FR-QB-02). Visibility is driven by `Ams.Audit.Engine`. Auto-save on every change (FR-AUD-05) |
| GPS / check-in | `Geolocation` (MAUI Essentials) with high accuracy and a timeout. Distance to the facility pin is shown on device; the server computes the authoritative 500 m flag |
| Camera / photos | `MediaPicker` (or CameraView from the toolkit for the selfie). **Re-encode with SkiaSharp to ≤1.5 MB, then copy the EXIF block back** with an EXIF library (for example `MetadataExtractor` to read, plus a writer). Re-encoding drops EXIF by default and NFR-PER-04 needs time and GPS kept |
| Signatures | `DrawingView` (Community Toolkit) for attendees and the closing-meeting NC sign-off (FR-VIS-04, FR-NC-03) |
| Background upload | Platform-specific: Android **WorkManager** (or a foreground service with a progress notification); iOS **`NSURLSession` background transfer**. Chunked, resumable, presigned uploads. This is the most platform-specific code in the app; budget for it |
| Auth | OIDC Authorization Code + PKCE against OpenIddict via `WebAuthenticator`. Refresh token in `SecureStorage`, **bound to a device key pair** created at first login |
| Remote wipe | On `410 Wiped` or a revoked device: delete the SQLite DB, the media cache and the secure-storage keys, then sign out |
| Offline start | Downloaded audits open from local SQLite only, with no network call on the open path (NFR-PER-02: <3 s) |
| i18n | `.resx` resources plus per-locale questionnaire text from the snapshot |
| Distribution | Play Store and App Store (or MDM / enterprise channel). CI on GitHub Actions with a macOS runner for the iOS build; Firebase / TestFlight for testers |
| Push | FCM (Android) and APNs (iOS) through `Plugin.Firebase` or a direct APNs integration, for "Auditor assigned" and "Report returned" |

**MAUI risks to plan for:**

- Background transfer and EXIF preservation are not built into MAUI and need platform code on Android and iOS. Prototype both in the first phase 2 sprint.
- Building iOS requires a Mac (local or CI runner) and an Apple Developer account.
- MAUI UI performance on low-end Android phones with long questionnaires: use virtualised `CollectionView`, one section per page, and test on a budget device early.

## 5. Data (PostgreSQL)

- **Version:** PostgreSQL 17 (managed), with extensions `postgis` (pins, distance), `pgcrypto`, `citext`, and `pg_partman` for log partitions.
- **One database, one schema per module**, one EF Core migrations history per module. Primary keys are UUIDv7 (time-ordered, safe for offline client generation). Business numbers are separate columns.
- **Conventions:** `created_at/by`, `updated_at/by`, a `xmin`-based optimistic concurrency token, soft delete only where retention requires it.
- **jsonb** for template snapshots, answers, fee-line breakdowns and audit-log before/after. Relational tables for anything filtered or joined.
- **Distance check** (FR-VIS-01, AC 5): `ST_DistanceSphere(checkin_point, facility_pin) > 500` sets `visit.distance_flag`. The flag shows on the audit and in review.
- **Reporting** (§6.2): materialised views in a `reporting` schema, refreshed by Hangfire. Dashboards read only from these.
- **Retention** (NFR-PII-06): a `consent.retention_policy` table lists data type, period and action (delete or anonymise). A nightly job applies it and logs what it did.
- **DB roles:** `ams_app` (normal), `ams_restricted_reader` (exact dates), `ams_auditlog_writer` (insert-only), `ams_migrator` (DDL, CI only).

## 6. Data residency: regional cells (NFR-PII-07, NFR-BAK-05)

The plan is a **cell per data region**. A cell is the full stack (API, Worker, PostgreSQL, object storage, KMS keys) deployed in a region pair: India primary with an India secondary, and an EU primary with an EU secondary.

- **Global plane** (lives in the India cell, replicated read-only to other cells): staff users and roles, settings, rate cards, questionnaire templates, and the **client directory** (`client_id → region`).
- **Regional plane:** everything belonging to a client (contacts, KYC, enrollments, audits, evidence, invoices).
- The Next.js BFF resolves the region from the client directory and calls the matching regional API. Cross-region dashboards fan out and aggregate only non-PII metrics.
- **Phasing:** phases 1–3 run a single India cell, but the code already treats `data_region` as routing data, avoids cross-client joins in transactional paths, and keeps regional keys and buckets configurable. Phase 4 adds the EU cell by deploying the same artifacts, with no rewrite.

## 7. Infrastructure and operations

| Concern | Proposal (Azure shown; AWS equivalents in brackets) |
|---|---|
| Compute | Azure Container Apps: `api`, `worker`, `web` (Next.js standalone), `clamav` [ECS Fargate] |
| Database | Azure Database for PostgreSQL Flexible Server, zone-redundant HA, **35-day PITR** (NFR-BAK-02), **cross-region read replica** for RPO ≤15 min (NFR-BAK-04) [RDS/Aurora PostgreSQL] |
| Regions | Central India primary + South India secondary; EU cell West Europe + North Europe [ap-south-1 / ap-south-2; eu-central-1 / eu-west-1] |
| Files | Blob Storage GRS/object replication, SSE with customer-managed keys [S3 + CRR + SSE-KMS] |
| Keys and secrets | Key Vault per region, separate backup keys (NFR-BAK-03) [KMS + Secrets Manager] |
| Edge | Front Door + WAF, TLS 1.2+, HSTS (NFR-SEC-04) [CloudFront + WAF] |
| Monthly backups | Long-term retention job: logical dump → immutable storage for 12 months |
| Observability | OpenTelemetry → Application Insights / Grafana; alerts on breach signals (mass export, repeated KYC reveals, auth anomalies) to Admin within 1 hour (NFR-PII-08) |
| IaC / CI/CD | Bicep or Terraform; GitHub Actions: build → unit tests → Testcontainers integration tests → OpenAPI client drift check → container scan → deploy to staging → Playwright e2e → manual gate to prod |
| DR | Runbook and scripted restore into the secondary region; quarterly drill with signed report (NFR-BAK-06, AC 9) |
| Security | OWASP ZAP baseline in CI, dependency and SAST scanning, annual pen test (NFR-SEC-06) |

Availability target 99.5% (NFR-PER-03): achievable with zone-redundant DB plus 2+ replicas of each container.

## 8. Mapping to release phases (SRS §6.4)

| Phase | Build |
|---|---|
| **0: Foundations** (before phase 1) | Repo, solution skeleton, CI/CD, IaC for the India cell, identity (OpenIddict, 2FA, roles/permissions), audit log, outbox and notifications core, file pipeline with scan, field encryption, numbering, Next.js shell with BFF auth and design system, i18n scaffolding |
| **1: Commercial** | clients, consent, enrollment (including public link), research, commercial (rate card, revisions, agreement, e-sign), billing (proforma, payments, credit exception, GST invoice + IRN) |
| **2: Audit operations** | scheduling (restricted dates, eligibility, calendar), questionnaire builder and versioning, sync API, **MAUI auditor app** (sprint 1 spike: background upload + EXIF on both platforms), visits, execution, NCs |
| **3: Closure and quality** | CAP portal, review and return, PDF report, evidence ZIP, release, dashboards |
| **4: Compliance hardening** | DSR workflow, retention automation, EU cell, pen test, restore drill sign-off |

Note: field encryption, the audit log, consent-before-PII and the date disclosure guard sit in **phase 0–2, not phase 4**. Adding them later would mean migrating live PII.

## 9. Decisions needed

| ID | Decision | Recommendation | Depends on SRS open issue |
|---|---|---|---|
| D1 | **Auditor app shell.** ~~Open~~ **Decided: .NET MAUI**, developed separately (§4A). A Next.js PWA was rejected because iOS can evict its storage and does not allow background upload. | MAUI, sharing `Ams.Audit.Engine` and `Ams.Sync.Contracts` with the API. Confirm Sai Smart Audit is not mandated. | Product home; Offline |
| D2 | **Electemb CRM coupling.** Does the AMS call the CRM for the customer master, quotation, proforma, invoice and receipt, or own them? This affects billing ownership and invoice numbering. | Keep `commercial`/`billing` behind `ICrmGateway`. If the CRM has a usable API, use it as system of record for invoices; otherwise the AMS owns them and syncs. Need CRM tech details. | Product home |
| D3 | **Cloud provider** | Azure (best fit for .NET, managed PostgreSQL with 35-day PITR and cross-region replicas, India region pair). AWS is equally viable. | — |
| D4 | **Identity.** Self-hosted OpenIddict vs Keycloak vs Entra External ID | OpenIddict: no extra service to run, full control over device binding and per-role 2FA. | — |
| D5 | **Client vs paying party** | Model `Client` (facility) and `PayingParty` (optional brand) separately on the enrollment, defaulting to the facility. This covers every answer to the open issue. | Client definition |
| D6 | **PDF engine licence** | Check QuestPDF licence tier against company revenue; fallback is HTML→PDF with Chromium. | — |

Business inputs needed before the relevant phase: rate-card rules, rotation period, retention periods, Higg FEM question licensing, and Worldly export format. All are stored as configuration, so the architecture does not depend on their answers.
