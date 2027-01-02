# Audit Consultancy CRM: Application Architecture

Status: Proposed, v0.2 (2026-12-26). Replaces v0.1.
Source: [SRS v2.0](SRS.md), which updates the original [SRS v1.0 PDF](Higg-FEM-Audit-Management-System-SRS.pdf)
Related: [Entity plan](ENTITIES.md)
Stack: ASP.NET Core Web API (.NET 10 LTS) · Next.js (App Router, SSR) · PostgreSQL

---

## 1. Scope

### 1.1 What we are building

A customised CRM for the consultancy. It manages clients from lead to payment, allocates **internal and external auditors**, and tracks each audit until it closes.

The audit itself is performed on the scheme's own portal, such as Sedex or Worldly (Higg). The portal holds the questionnaire, evidence, findings and official report. The CRM holds a reference to that record and tracks its progress.

| The CRM owns | The audit portal owns |
|---|---|
| Leads, clients, contacts, KYC, consent | Self-assessment and questionnaire |
| Client research and Go / No-go | Audit answers, evidence and scoring |
| Quotations, agreements, invoices, payments | Findings and corrective action content |
| Auditor pool, qualifications, availability, allocation | Official audit report |
| Audit dates, visit confirmation, status, deadlines | Scheme-side submission and publication |
| External auditor terms, fees and expenses | |

### 1.2 Changes from SRS v1.0

SRS v1.0 described a system in which the audit is performed. This table summarises what [SRS v2.0](SRS.md) changed.

| SRS area | Treatment | Reason |
|---|---|---|
| Enrollment, KYC, consent (FR-ENR-*) | **Keep**, and add leads and follow-ups | Core CRM |
| Client research (FR-RES-*) | **Keep** | Consultancy's own decision |
| Quotation, agreement (FR-QT-*) | **Keep**, priced per scheme | Core CRM |
| Proforma, payment, invoice (FR-FIN-*) | **Keep** | Core CRM |
| Scheduling, allocation (FR-SCH-*) | **Keep and extend** to external auditors | Main purpose of the system |
| Visit tracking (FR-VIS-01, 02, 05) | **Simplify:** check-in/out from a phone browser, plus expenses. Selfie off by default | Confirms attendance and lifts date secrecy |
| Meeting log, attendee signatures, offline (FR-VIS-03, 04, 06) | **Remove** | Audit records belong on the portal |
| Questionnaire builder (FR-QB-*) | **Remove** | On the portal |
| Audit execution (FR-AUD-*) | **Remove** | On the portal |
| Non-conformities, CAP (FR-NC-*, FR-CAP-*) | **Reduce to a tracker:** reference, severity, due date, status, reminders | Content is on the portal |
| Report review (FR-REV-01 to 03) | **Simplify:** internal quality check, set per scheme | Reviewer still cannot be the auditor |
| Report PDF and evidence pack (FR-REV-04) | **Remove.** Store a copy of the portal report if permitted | Report comes from the portal |
| Release, portal reference (FR-REV-05, 06) | **Keep**, for every scheme | Tracking |
| Offline auditor app, photo sync, device wipe (NFR-PER-02, 04, part of NFR-SEC-03) | **Remove** | No fieldwork is captured here |
| Security, PII, KYC, backup, audit trail (§5) | **Keep**, except response hashing | CRM still holds KYC and personal data |
| Audit types other than Higg FEM (§1.2 exclusion) | **Now in scope** | Multiple portals |

### 1.3 Assumptions to confirm

1. The CRM serves one consultancy, not several customers on a shared platform.
2. Advising factories is not part of phase 1. The customer has yet to decide on it (D3).
3. Portal status and references are entered by hand in version 1, mainly by the auditors.
4. Auditors use the CRM in a phone browser, and no native app is needed.

## 2. What shapes this design

| # | Driver | Refs | Consequence |
|---|---|---|---|
| 1 | **Allocation across internal and external auditors** | FR-SCH-05 to 07 | One auditor pool with an engagement type. Qualifications are held per scheme. External auditors also have terms, fees and restricted access |
| 2 | **Several schemes and portals** | §1.1 | Schemes, stages, required qualifications and deadlines are data, not code |
| 3 | **Secret audit dates** | FR-SCH-03/04, AC 2, 3 | Exact dates are stored apart and read through one guarded path. Outbound messages pass a disclosure guard |
| 4 | **Workflow gates** | FR-FIN-03, FR-RES-03, FR-REV-03 | State machines with guards in the domain layer |
| 5 | **Role, ownership and field-level access** | §2.4, NFR-SEC-01/05 | Permissions, resource checks and role-specific responses |
| 6 | **PII, KYC and compliance** | NFR-PII-*, NFR-KYC-* | Encryption, short-lived file links, consent checks, retention |
| 7 | **Audit trail** | §5.5 | Append-only log with a hash chain and restricted values redacted |

## 3. Architectural style: modular monolith

One .NET Web API and one worker, split into modules that each have their own PostgreSQL schema.

```mermaid
flowchart LR
  subgraph Users
    W[Office staff]
    A[Internal and external auditors<br/>phone or desktop browser]
    P[Clients<br/>token links]
  end
  subgraph Cloud [India region]
    BFF[Next.js server<br/>BFF + SSR]
    API[CRM Web API<br/>modular monolith]
    JOB[Worker<br/>jobs + outbox]
    PG[(PostgreSQL)]
    OBJ[(Object storage)]
    KMS[[Key management]]
  end
  W --> BFF
  A --> BFF
  P --> BFF
  BFF --> API
  API --> PG
  API --> OBJ
  API --> KMS
  JOB --> PG
  JOB --> EXT[Email · WhatsApp · e-sign · GST IRP · Maps]
  A -. perform audit .-> PORTAL[Audit portals<br/>Sedex, Worldly, others]
  PORTAL -. status and references<br/>entered by hand in v1 .-> BFF
```

### 3.1 Modules

| Module (schema) | Owns | SRS |
|---|---|---|
| `identity` | Users, roles, permissions, 2FA, sessions, client access tokens | NFR-SEC-02/03 |
| `crm` | Leads, companies, facilities, contacts, KYC documents, activities, follow-ups | FR-LED-*, FR-ENR-02..04, 06, 08 |
| `consent` | Consent records, notice versions, data subject requests, retention. Consents, their links and data requests are built inside the Clients module (schema `crm`); the retention rules are in `administration` | FR-ENR-05, NFR-PII-* |
| `enrollment` | Audit request, scheme, scope, lifecycle. Built inside the Clients module (schema `crm`), so one application saves client, facility, consent, KYC and enrollment together | FR-ENR-01, 07 |
| `research` | Checklist, risk rating, Go / No-go. Built inside the Clients module (schema `crm`), so a decision closes the enrollment and sets the client's risk together | FR-RES-* |
| `commercial` | Rate cards, business details, quotation revisions, discounts, agreements, client signing link. Built inside the Clients module (schema `crm`), so a quotation reads the enrollment, company and facility directly | FR-QT-* |
| `billing` | Proforma, payments, credit exceptions, GST invoices, credit notes, ageing. Proformas, payments, credit exceptions, bank accounts, tax invoices, credit notes and ageing are built inside the Clients module (schema `crm`), so signing an agreement and raising its proforma are one transaction | FR-FIN-* |
| `auditors` | Auditor pool, audit firms, qualifications, availability, conflicts, external terms. Built as its own module (schema `auditors`); it reads companies and schemes through the other modules' contracts | FR-ADR-*, FR-SCH-05 |
| `scheduling` | Audits, dates, offers, allocation, visits, internal review. Audits, dates, eligibility, offers, visits, expenses, internal review, portal tracking with the release of the report, findings, closing, auditor payables, history, the calendar and the allocation settings are built as their own module (schema `scheduling`); it reads cleared engagements from Clients and the roster from Auditors through their contracts | FR-SCH-*, FR-VIS-*, FR-REV-* |
| `portals` | Schemes with their portal stages, limits and severities, and the screen to change them. Portal references, stage history, the report copy and findings are built in `scheduling`, because they move the audit's status | FR-PRT-*, FR-NC-*, FR-CAP-*, FR-REV-06 |
| `payables` | External auditor fees, auditor expenses, approval, payment status. Built inside the Scheduling module (schema `scheduling`) | FR-PAY-*, FR-VIS-05 |
| `notifications` | Templates, disclosure guard, inbox, dispatch. Templates and the guard on their wording are built in `administration`; the inbox and dispatch are not built | §3.13 |
| `auditlog` | Append-only activity and file access log. Built in `shared` with a hash chain; its screen is in `administration` | §5.5 |
| `reporting` | Read models for dashboards. Reports are built in the web application from the lists of each module, so the permissions and the rules for secret dates apply unchanged | §6.2 |
| `administration` | Message templates, retention rules and the nightly job, audit log screen. Each module removes its own data through `IRetentionTask` | NFR-PII-06, §3.13, §5.5 |
| `shared` | Numbering, countries, currencies, tax rates, settings | §4.3 |

**Module rules** (enforced by architecture tests):
- A module exposes only its `Contracts` project and never queries another module's tables.
- Cross-module side effects use integration events through a transactional outbox. For example, `AdvanceSatisfied` makes an audit ready to schedule.
- Cross-module reads use the other module's query contract or a `reporting` read model.

## 4. Auditors and allocation

### 4.1 Internal and external auditors

| | Internal | External |
|---|---|---|
| Relationship | Employee | Freelancer, or supplied by an audit firm |
| Onboarding | User account, qualifications | Also KYC, signed terms and confidentiality agreement, bank details |
| Availability | Leave and audit calendar | Declares available dates |
| Cost | Man-day cost for utilisation reports | Agreed fee per day or per audit, by scheme |
| After the audit | Expense claim | Fee and expense payable |

The pool records three employment types: full time (internal), freelancer and contract (both external; a contract has a period and may be through an audit firm). Every auditor has a login, a CV and an audit history, and must accept the code of conduct in force before any offer.
| Access | Own audits | Own audits only. No client pricing, research findings or other auditors |

An external auditor cannot be offered work until terms are signed and KYC is verified. When the engagement ends, access is revoked and history is kept.

Every auditor has **scheme qualifications**: scheme, registration number, valid from and to, and proof document. The system warns before expiry and excludes expired auditors.

### 4.2 Eligibility (FR-SCH-06, AC 4)

An auditor appears in the eligible list only when all of these hold:

1. Qualified for the scheme on the audit date.
2. Available, with no clashing audit, leave or travel day.
3. No declared conflict with the facility, its company or its paying party.
4. Rotation rule met.
5. For external auditors, onboarding complete and engagement active.

Results are ranked by distance, language and cost. Operations can choose a lower-ranked auditor but cannot bypass these rules.

Research checks for conflicts before any auditor is assigned, so the conflict check runs **again at offer and at acceptance**.

### 4.3 Offer and acceptance (FR-SCH-07)

`Offered → Accepted / Declined / Expired / Withdrawn`

- The offer shows the client, location, scheme, man-days and fee. The auditor must declare any conflict before accepting.
- For unannounced and semi-announced audits, the offer shows only a date range. The exact date appears **after acceptance**, so an auditor who declines never learns it.
- A decline needs a reason and returns the audit to Operations. Offers expire after a period set by Admin.
- Reassignment removes the previous auditor's access at once.

## 5. Audit tracking

### 5.1 Lifecycle

`Awaiting payment → Ready to schedule → Scheduled → In progress → Fieldwork done → Under review → Submitted on portal → Report released → Findings open → Closed`

An audit can also be `Returned` from review, or `Cancelled`.

| Transition | Guard |
|---|---|
| To Ready to schedule | Advance received or credit exception approved (AC 1) |
| To Scheduled | Date set and an auditor has accepted |
| To In progress | Check-in recorded, or confirmed by Operations with a reason |
| To Submitted on portal | Portal reference entered. Review approved if the scheme requires it, by someone other than the auditor (AC 6) |
| To Closed | No findings open in the tracker |

Transitions are intent endpoints, such as `POST /audits/{id}/confirm-fieldwork`, not a generic status update.

### 5.2 Schemes and portals

`portals.scheme` is configuration: name, portal, required qualification, review required (Y/N), findings severities and default due days. Adding a scheme needs no code change.

For each audit the CRM records the portal reference, record link, submission date, publication date and stage history. It also stores a copy of the report where the scheme's terms allow it.

**Portal passwords are never stored in the CRM.** Auditors sign in to each portal with their own account.

Version 1 is manual, with reminders when a stage has not been updated. An `IAuditPortalGateway` port allows an API or file import later if a portal offers one. Screen scraping is not planned.

### 5.3 Findings tracker

Each finding holds the portal reference, a short title, severity, due date and status (`Open → Submitted → Closed`, or `Overdue`). The factory responds on the portal, and the CRM sends reminders and escalates overdue items to Operations.

### 5.4 Visit confirmation

The auditor checks in and out from a phone browser with time and GPS. A check-in more than 500 m from the facility pin is flagged (AC 5). If there is no signal, Operations confirms the visit manually with a reason.

Built in the Scheduling module. The browser asks the phone for its location and sends it with the check-in; the server measures the distance to the facility pin and stores it with the visit, so the flag does not depend on what the page shows. The allowed distance is a setting (500 m at first). Check-in moves the audit to In progress and is the moment a secret date opens; check-out, or Operations confirming for the auditor, moves it to Fieldwork done. A manual confirmation sets the audit date to the day of arrival. Expense claims belong to the same module: they need a visit, carry a receipt in the file store, and are approved or rejected by Operations.

## 6. Secret audit dates

| Audit type | Who can see the exact date before check-in |
|---|---|
| Announced | Everyone with access to the audit, and the client |
| Semi-announced | Operations, the accepted auditor, the Reviewer. The client and Sales see only the window |
| Unannounced | Operations and the accepted auditor only |

This follows FR-SCH-03/04 and the SRS §2.4 matrix. **Admin and Finance are not on the list for secret dates.**

- **Storage:** the date is held in `scheduling.audit_schedule_restricted`. Only a dedicated database role can read it, through one guarded reader.
- **Responses:** other roles receive a type with no date field at all, rather than an empty one.
- **Messages:** every message declares its audience. The disclosure guard blocks unannounced audits to clients and Sales, and exact dates for semi-announced ones.
- **Audit log:** the log records that the date changed but not its value. Reviewers can read the log, so the values go to a restricted history table instead.
- **Indirect leaks:** auditor calendars show "Busy" to roles without access, for the whole told range of a semi-announced audit and not at all for an unannounced one, since exact days would give the date away. Typed reasons that may name a secret date are sealed with it. Expenses and payables stay hidden from other roles until check-in. Reports and exports use the same rules.

## 7. Backend

### 7.1 Solution layout

```
backend/src/
  Crm.Api/                      # Host: auth, middleware, OpenAPI
  Crm.Worker/                   # Host: jobs, outbox dispatcher
  BuildingBlocks/
    Crm.SharedKernel/
    Crm.Infrastructure.Common/  # EF conventions, outbox, encryption, audit log, storage, numbering
    Crm.Web.Common/             # Permission-based authorization, current user, result-to-HTTP mapping
  Modules/
    Scheduling/
      Crm.Scheduling.Domain/          # Aggregates and state machines
      Crm.Scheduling.Application/     # Handlers, validation, authorization
      Crm.Scheduling.Infrastructure/  # DbContext, migrations, adapters
      Crm.Scheduling.Contracts/       # Public DTOs, events, query interfaces
      Crm.Scheduling.Endpoints/
    Clients/                          # Built: leads, companies, contacts, KYC documents, facilities, enrollments, consent, client links, client research, rate cards, quotations, agreements, proformas, payments, tax invoices, credit notes (schema crm)
    Portals/                          # Built: the scheme catalogue and its administration (schema portals)
    Auditors/                         # Built: audit firms, auditors, qualifications, conflicts, leave and availability (schema auditors)
    Scheduling/                       # Built so far: audits, dates, eligibility, offers, visits, expenses, internal review, portal tracking, findings, payables, history, calendar, settings (schema scheduling)
    Administration/                   # Built: message templates, retention, audit log screen (schema administration)
backend/tests/
  Crm.ArchitectureTests/
  Crm.<Module>.UnitTests/
  Crm.IntegrationTests/         # Testcontainers PostgreSQL
  Crm.AcceptanceTests/          # One test per retained SRS criterion
frontend/                       # Next.js
```

### 7.2 Key libraries

| Concern | Choice |
|---|---|
| API | Minimal APIs with built-in OpenAPI, which generates the TypeScript client |
| Data | EF Core + Npgsql; Dapper for heavy reports |
| Dispatch and mapping | Small in-house dispatcher or Wolverine; Mapperly |
| Validation | FluentValidation |
| State machines | `Stateless`, inside aggregates |
| Sign-in | ASP.NET Core Identity for credentials, lockout and TOTP. The API issues its own short-lived JWT access tokens and single-use refresh tokens (see §7.3). OpenIddict is deferred until a third party needs OAuth; optional Google / Microsoft sign-in later |
| Jobs | Hangfire with PostgreSQL storage |
| PDF (quotations, agreements, invoices) | QuestPDF (check licence tier) or headless Chromium |
| Excel import (leads, clients, auditors) | ClosedXML |
| Resilience | `Microsoft.Extensions.Http.Resilience` |
| Observability | OpenTelemetry + Serilog with PII masking |
| Testing | xUnit, Testcontainers, NetArchTest, Playwright |

### 7.3 Roles and authorization

Three kinds of account: **Employee** (staff, including internal auditors), **Auditor** (external) and **Customer**. A role can be held by one kind only.

Roles: Admin, Sales & Marketing, Operations, Finance, Reviewer, Internal Auditor, **External Auditor**, and **Customer** (reserved for the customer app and website; no permissions yet).

**Sign-in flow.** Password first. If the account or one of its roles requires two-factor authentication, the API answers with a 5-minute challenge instead of tokens, and the client completes it with an authenticator code or a recovery code. A user can tick "remember this device": the device then skips the code step for the number of days an administrator sets in the security policy (0 to 90; 0 turns it off). Shortening the period applies to devices already remembered.

**Sessions.** Access tokens last 5 minutes. Refresh tokens are single-use and rotate; replaying one ends the session. A session ends after 30 idle minutes or 12 hours, both configurable. Each request checks that its session is still alive, so sign-out, suspension and a role change take effect at once.

**Clients.** The web application, a future mobile app and partner systems use the same `/api/v1` endpoints and say what they are in `X-Client-Type`. Tokens are returned in the response body; the Next.js server keeps them in an encrypted httpOnly cookie.

1. **Permissions** follow the SRS §2.4 matrix, tightened by §6. Endpoints declare the permission they need.
2. **Ownership checks** cover the auditor's own audits, the owning Sales user, and reviewer ≠ auditor.
3. **Role-specific responses** leave out what a role must not see.

Two-factor sign-in is mandatory for Admin, Finance and Reviewer (NFR-SEC-02). It also covers Operations, who see secret dates, and External Auditors, who are outside the organisation.

PII is masked by default. A full view needs a reason and is logged (AC 7).

### 7.4 Clients and duplicates

A **company** has one or more **facilities**, and an optional **paying party** covers a brand that pays for the audit.

SRS v1.0 rejected a repeated GSTIN, but factories of one company in the same state can share one. GSTIN is therefore matched at **company** level and offers to add a facility. The scheme's facility ID stays unique per facility.

### 7.5 Billing and payables

- **Receivables:** proforma, part payments, GST tax invoice, IRN when required, credit notes and ageing.
- **Payables:** accepting an offer fixes the fee. The payable is raised after fieldwork, then approved by Operations and marked paid by Finance. Tax deduction rules for external auditors need the accountant's input.
- **Margin:** revenue less auditor fees and expenses per audit, visible to Admin and Finance only.
- **Numbering:** gap-free sequences allocated in the business transaction, in the SRS §4.3 formats. Audit numbers stay `AUD-YYYY-NNNN` for all schemes.

### 7.6 Files, KYC and encryption

- Uploads go straight to a quarantine area, are virus scanned, then released. PDF, JPG and PNG up to 20 MB (NFR-KYC-06).
- Files are encrypted at rest. ID and bank numbers are also encrypted at field level, with a blind index for matching. Keys rotate yearly.
- Downloads are watermarked, use a 5-minute link, and need a logged reason for KYC.
- External auditors' KYC and bank details get the same protection as clients'.

### 7.7 Audit trail

Each change is logged in the same transaction with user, time, IP and before/after values. PII is masked and secret dates are redacted (§6). The table is append-only, partitioned monthly, hash-chained and kept for 7 years.

### 7.8 Notifications

Event → audience and channel → disclosure guard → template → outbox → worker with retries. Channels are in-app, email and WhatsApp Business. SRS §3.13 lists the events.

## 8. Frontend (Next.js)

- Server Components for list and detail pages, targeting 2 seconds (NFR-PER-01).
- The Next.js server holds the session in an encrypted httpOnly cookie, so tokens never reach the browser. 30-minute idle timeout.
- Tailwind + shadcn/ui with ElectEmb tokens, WCAG 2.1 AA, usable at 360 px. `next-intl` from the start, English at launch.

```
frontend/src/app/
  (auth)/
  (office)/
    dashboard/
    leads/  companies/[id]/  facilities/[id]/  follow-ups/
    enrollments/[id]/  research/  quotations/[id]/
    billing/  payables/
    audits/[id]/  allocation/  calendar/
    auditors/[id]/  audit-firms/
    reviews/  findings/
    reports/
    admin/ users roles schemes rate-cards settings retention audit-log
  (auditor)/                    # Mobile-first, internal and external
    offers/  my-audits/[id]/  availability/  expenses/  profile/
  client/[token]/               # Scoped, expiring links, no account
    enrollment/  agreement/  date-confirmation/  report/  consent/
```

## 9. Data

- PostgreSQL 17 (managed) with `postgis` for distance and `citext`. One schema and one migration history per module.
- UUIDv7 keys, business numbers in separate columns, optimistic concurrency on `xmin`.
- Database roles: `crm_app`, `crm_restricted_reader` (secret dates), `crm_auditlog_writer` (insert-only), `crm_migrator`.
- A nightly job applies the retention policies. It runs inside the API and is off until `Retention:Enabled` is `true`.

**Main new or changed entities**

| Entity | Key fields |
|---|---|
| Lead / Activity | source, owner, stage, next follow-up |
| Company / Facility | GSTIN or tax ID / address, pin, scheme facility IDs, data region |
| Scheme | portal, required qualification, review required, due-day defaults |
| Auditor | type (internal / external), firm, base location, languages, status |
| Auditor qualification | scheme, registration number, validity, proof |
| Auditor terms | fee basis, rate, currency, agreement file, validity |
| Audit offer | audit, auditor, fee, status, conflict declaration, expiry |
| Portal record | audit, reference, link, stage, submission and publication dates, report file |
| Finding | portal reference, title, severity, due date, status |
| Payable | auditor, audit, fee, expenses, tax, status |

## 10. Data residency

Version 1 runs in India, with replication to a second Indian region. Every client carries a `data_region`.

NFR-PII-07 keeps EU client data in the EU, but regions are scheduled for phase 4. Until an EU deployment exists, the system **blocks enrollment of clients assigned to the EU region** unless their agreement allows transfer. The EU deployment uses the same build with its own database, storage and keys.

## 11. Infrastructure and operations

| Concern | Proposal (Azure; AWS is equally viable) |
|---|---|
| Compute | Container Apps: `api`, `worker`, `web`, `clamav` |
| Database | PostgreSQL Flexible Server, zone-redundant, 35-day point-in-time recovery, cross-region replica |
| Regions | Central India primary, South India secondary |
| Files and keys | Blob Storage with replication; Key Vault, separate backup keys |
| Edge | Front Door + WAF, TLS 1.2+, HSTS |
| Recovery | RPO 15 minutes, RTO 4 hours, quarterly drill, monthly backups kept 12 months |
| CI/CD | GitHub Actions: build, tests, API client drift check, scans, staging, end-to-end tests, manual production gate |
| Monitoring | OpenTelemetry, with alerts on mass export, repeated KYC views and sign-in anomalies |

## 12. Release phases

| Phase | Build |
|---|---|
| **0: Foundations** | Solution skeleton, CI/CD, sign-in and roles, audit log, outbox, file pipeline, encryption, numbering, web shell |
| **1: CRM and commercial** | Leads, companies, facilities, KYC, consent, enrollment, research, quotation, agreement, proforma, payment, invoice |
| **2: Auditors and allocation** | Auditor pool, external onboarding, qualifications, availability, eligibility, offers, secret dates, calendar, visit confirmation |
| **3: Tracking and closure** | Schemes, portal stages, internal review, report release, findings tracker, payables, dashboards |
| **4: Compliance hardening** | Data subject requests, retention automation, EU deployment if needed, penetration test, restore drill |

If allocation is the most urgent need, phase 2 can come before quotations and invoicing, with payment status set by hand until billing is ready.

## 13. Decisions

**Settled**

| Topic | Outcome |
|---|---|
| Where the audit is performed | On the scheme portal, not in this system |
| .NET MAUI offline auditor app | Removed |
| Questionnaire engine and offline sync | Removed |
| Launch portals (D1) | Sedex and Worldly (Higg FEM). Auditors do the portal work |
| Electemb CRM (D2) | Not used. This CRM is independent and owns quotations and invoices |
| External auditor access (D4) | They sign in themselves |
| External auditor payments (D7) | Recorded only, not paid through the system |
| Sign-in tokens | Self-issued JWT plus rotating refresh tokens, not OpenIddict, until a third party needs OAuth |
| Customer accounts | The account type and role exist now; customer screens come with the app and website |

**Still needed**

| ID | Question | Working assumption |
|---|---|---|
| D3 | Will the consultancy also advise the factories it audits? Customer to decide. If yes, allocation needs a check that blocks auditing a factory it advised | Not in phase 1 |
| D5 | Is GPS check-in needed, or is a manual confirmation enough? | GPS check-in, manual fallback |
| D6 | Is an internal review needed before portal submission? | Set per scheme |
| D8 | Will EU clients be enrolled before phase 4? | No |
| D9 | Cloud provider | Azure |

Business inputs needed before the relevant phase: rate cards, external auditor fee rules, rotation period, retention periods, and each scheme's auditor qualification and report-sharing rules.
