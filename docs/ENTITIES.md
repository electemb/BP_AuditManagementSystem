# Audit Consultancy CRM: Entity Plan

Status: Proposed, v0.1 (2027-01-01)
Source: [SRS v2.0](SRS.md) · [Architecture](ARCHITECTURE.md)

This is the list of entities the application needs, grouped by module. Each module owns one PostgreSQL schema and no module reads another module's tables ([architecture §3.1](ARCHITECTURE.md#31-modules)). The `identity` module is built; everything else is planned.

**Status key:** **Built** = in code with a migration and tests. **Planned** = designed here, not yet built. **Later** = needed only for the customer and auditor app and website, which are out of scope for now.

---

## 1. Who uses the system

There are three kinds of account. The kind decides which roles the account may hold and which business record it is linked to.

| User type | Who | Roles | Linked business record |
|---|---|---|---|
| Employee | Consultancy staff, including internal auditors | Admin, Sales & Marketing, Operations, Finance, Reviewer, Internal Auditor | `auditors.auditor` for internal auditors; none for other staff |
| Auditor | External auditors: freelancers or supplied by an audit firm | External Auditor | `auditors.auditor` |
| Customer | People at a client company, facility or paying party | Customer | `crm.contact` |

Customers do not sign in during version 1; they use single-purpose links. The Customer type and role exist now so that the customer app and website can be added without changing the identity model.

The link always points **from the business record to the user** (`auditor.user_id`, `contact.user_id`). The identity module knows nothing about auditors or contacts, so it never changes when those modules do.

## 2. Conventions for every entity

| Topic | Rule |
|---|---|
| Keys | UUIDv7, created by the application. Business numbers (ENR-2027-0001) are separate, unique columns |
| Names | Tables and columns in `snake_case`; one schema per module |
| Enums | Stored as text, so the data is readable and reordering an enum cannot corrupt it |
| Money | `numeric(18,2)` plus a currency code. Never floating point |
| Time | `timestamptz` in UTC. Dates without a time (audit date, due date) are `date` |
| Audit columns | `created_at`, `created_by`, `updated_at`, `updated_by` on every business entity |
| Concurrency | Optimistic, on PostgreSQL `xmin` |
| Deleting | Business records are not deleted. They are closed, cancelled or deactivated, so history and the audit trail stay intact |
| Cross-module references | Stored as an id with no foreign key across schemas. The owning module is asked through its contract |
| Files | An entity stores a `file_id` pointing at `shared.stored_file`, never a path or the bytes |
| Personal data | Columns marked 🔒 are encrypted at field level; columns marked 👁 are masked by default (NFR-PII-09, NFR-KYC-02) |
| Data region | Every company carries `data_region`; its records follow it (NFR-PII-07) |

## 3. How the main entities connect

```mermaid
erDiagram
  LEAD ||--o| ENROLLMENT : "converts to"
  COMPANY ||--|{ FACILITY : owns
  COMPANY ||--o{ CONTACT : has
  FACILITY ||--o{ ENROLLMENT : "is enrolled for"
  SCHEME ||--o{ ENROLLMENT : under
  ENROLLMENT ||--|| RESEARCH_FILE : "is researched in"
  ENROLLMENT ||--o{ QUOTATION : "is quoted by"
  QUOTATION ||--o| AGREEMENT : "is accepted as"
  AGREEMENT ||--|| PROFORMA : "is billed by"
  PROFORMA ||--o{ PAYMENT : receives
  PROFORMA ||--o| TAX_INVOICE : "becomes"
  AGREEMENT ||--|| AUDIT : "is delivered as"
  AUDIT ||--o{ AUDIT_OFFER : "is offered in"
  AUDITOR ||--o{ AUDIT_OFFER : receives
  AUDITOR ||--o{ AUDITOR_QUALIFICATION : holds
  SCHEME ||--o{ AUDITOR_QUALIFICATION : for
  AUDIT ||--o| VISIT : "is confirmed by"
  AUDIT ||--|| PORTAL_RECORD : "is tracked in"
  AUDIT ||--o{ FINDING : raises
  AUDIT ||--o{ PAYABLE : "costs"
  AUDITOR ||--o{ PAYABLE : "is owed"
  USER ||--o| AUDITOR : "signs in as"
  USER ||--o| CONTACT : "signs in as"
```

---

## 4. Entities by module

### 4.1 `identity`: who can sign in and what they may do

| Entity | Purpose | Key fields | Status |
|---|---|---|---|
| `user` | An account | email, full_name, user_type, status (Invited / Active / Suspended / Deactivated), password hash, lockout, two-factor flag, last_sign_in_at | Built |
| `role` | A named set of permissions | name, description, assignable_to (user type), requires_mfa, is_system | Built |
| `role_permission` | One cell of the permission matrix | role_id, permission, scope (All / Own) | Built |
| `user_role` | Which roles a user holds | user_id, role_id | Built |
| `user_session` | One sign-in on one device | user_id, client_type (Web / Mobile / Api), authentication_methods, ip, user_agent, idle_expires_at, absolute_expires_at, revoked_at, revoked_reason | Built |
| `refresh_token` | Single-use token that renews a session | session_id, token_hash, expires_at, consumed_at | Built |
| `trusted_device` | A device that may skip the two-factor step | user_id, token_hash, name, created_at, last_used_at, expires_at, revoked_at | Built |
| `security_policy` | Sign-in rules an administrator can change (one row) | mfa_remember_device_days, session_idle_timeout_minutes, session_lifetime_hours | Built |
| `security_event` | Append-only record of sign-ins, failures and security changes | type, user_id, actor_id, ip, user_agent, detail, occurred_at | Built |
| `user_token` | Authenticator key and recovery codes | user_id, name, value | Built |
| `data_protection_key` | Keys that protect invitation and reset links | xml | Built |
| `client_access_link` | A single-purpose link for a client with no account | token_hash, purpose (Enrollment / Agreement / DateConfirmation / Report / Consent), subject_id, expires_at, used_at, revoked_at | Planned |
| `api_client` | Another system allowed to call the API | client_id, secret_hash, name, scopes, owner, status | Later |

### 4.2 `shared`: reference data used everywhere

| Entity | Purpose | Key fields | Status |
|---|---|---|---|
| `number_sequence` | Gap-free business numbers | key (ENR, QT, PI, INV, RC, AUD), period, next_value | Planned |
| `country`, `state` | Addresses and GST place of supply | code, name, gst_state_code | Planned |
| `currency`, `exchange_rate` | INR and USD billing | code, rate, valid_from | Planned |
| `tax_rate` | GST rates by period | sac_code, rate, valid_from, valid_to | Planned |
| `organisation_setting` | The consultancy's own details and defaults | legal_name, gstin 🔒, address, bank details 🔒, default advance %, discount limit, rotation months, check-in radius, alert days | Planned |
| `stored_file` | Every uploaded or generated file | storage_key, file_name, content_type, size, sha256, scan_status (Quarantined / Clean / Infected), encryption_key_ref, data_region, uploaded_by | Planned |

### 4.3 `crm`: leads and clients

Built in the Clients module (`backend/src/Modules/Clients`). Table names are plural in the database.

| Entity | Purpose | Key fields | Links to | Status |
|---|---|---|---|---|
| `leads` | A prospect | business_name, scheme_code, source, country, city, workers, estimated_value, contact_name 👁, phone 👁, email 👁, owner_id, stage (New / Contacted / Qualified / Converted / Lost), lost_reason, next_follow_up_on, consent_at, consent_notice_version | lead_activities, enrollment (later) | Built |
| `lead_activities` | A call, meeting or note. Never edited | lead_id, type (Call / Meeting / Note), occurred_on, summary, recorded_by | leads | Built |
| `companies` | The legal entity | legal_name, trade_name, relationship (Factory / Brand), country, state, city, tax_id (unique), website, owner_id, status, data_region (India / EuropeanUnion), eu_transfer_allowed, risk (Pending until research), client_since | facilities, contacts, kyc_documents | Built |
| `contacts` | A person at a company | company_id, full_name 👁, role, phone 👁, email 👁, consent_at, consent_recorded_by | companies | Built |
| `kyc_documents` | Proof of a company's legal identity | company_id, type, protected_number 🔒, number_tail, issued_on, expires_on, file_id, verified_by, verified_at | companies, shared.stored_files | Built |
| `facilities` | The factory audited | company_id, name, type, products, workers, processes, wastewater_treated_on_site, address, city, postal_code, latitude, longitude | companies | Built |
| `facility_portal_ids` | The facility's ID on a scheme portal | facility_id, scheme_code, value (unique per scheme) | facilities | Built |
| `facility_blackouts` | Days a facility cannot be audited | facility_id, starts_on, ends_on, reason | facilities | Built |
| `import_batch`, `import_row` | An Excel import and its row errors | kind (Leads / Clients / Auditors), file_id, status, row_number, error | | Planned |

Differences from the first plan, and why:

- A lead and a facility refer to a scheme by its code (`SMETA`), not its id, so the clients module needs nothing from the portals schema.
- Phone and email are stored in the clear and masked by the API. They are shown in full only to the owner or an administrator, after a reason that is written to the audit log. Column encryption for them is still to do, together with the blind index on `tax_id`.
- A contact belongs to a company only. Linking a contact to a facility and to a sign-in comes with the customer app.
- Consent for a lead or a contact added by hand is recorded on that record. Consent given with an enrollment is kept in `consents` (section 4.5). The consent register (section 4.4) shows the second kind.

Also built in `shared` (section 4.2): `audit_entries` (who did what to which record, with the reason for reveals, file views and KYC deletions) and `stored_files` (files on local disk in Development, with a SHA-256; virus scanning and object storage are still to do). In `portals` (section 4.11): `schemes`, seeded with Sedex SMETA, Higg FEM and SLCP.

### 4.4 `consent`: personal-data consent and requests

Built inside the Clients module (schema `crm`), next to the enrollments that the consents come from. The retention rules are in the Administration module (schema `administration`).

| Entity | Purpose | Key fields | Status |
|---|---|---|---|
| `privacy_notice` | A version of the notice people agree to | version, language, body, published_at | Planned |
| `consents` | One person's consent for one purpose | see section 4.5, with withdrawn_at, withdrawn_by, withdrawal_note | Built |
| `consent_links` | A private link for the person who gave a consent | token_hash, company_id, subject_name, created_by, created_at, expires_at (30 days) | Built |
| `data_requests` | A request to see, correct or delete personal data | number (`DR-NNN`), type, person_name, company_id, received_on, due_on (30 days), identity_checked, details, completed_on, outcome, recorded_by, completed_by | Built |
| `retention_policies` | How long each kind of record is kept, and the last run of the nightly job | kind, keep_for, unit (Months / Years), action (Delete / Anonymise), last_run_on, last_removed | Built |

Rules in the code:

- All of it needs `admin.data_requests.manage`, which Admin holds, apart from what a person does through their own link.
- The register holds the consents given with an enrollment. Consent for a lead or a contact added by hand stays on that record.
- A withdrawal is for one purpose and is final. An enrollment whose consent for audit services is withdrawn gets no new quotation. The other purposes have no processing yet that a withdrawal could stop.
- Only the SHA-256 of a link's token is stored. The link shows what the person agreed to for the company, and lets them withdraw it or send a request about their data.
- A request is completed with the person's identity checked and an outcome in writing. The export holds everything kept about the person at the company, and each export is logged.
- There are seven kinds of retention: audit records, audit log, check-in locations, KYC documents, lead contact details, auditor bank details and consent records. Each module removes its own data (`IRetentionTask`). Only lead contacts and consents can be anonymised; the rest are deleted.
- KYC documents and consents are kept while the client has a newer enrollment. An audit that still owes its auditor money is kept. Quotations and invoices are never removed by the job.
- The job runs after 02:00 India time, once a day for each kind, and only when `Retention:Enabled` is `true`. It is off by default until the periods are confirmed with counsel.

### 4.5 `enrollment`: a request for an audit

Built inside the Clients module (schema `crm`), so that one application saves the company, facility, contacts, consent, KYC documents and the enrollment in a single transaction.

| Entity | Purpose | Key fields | Links to | Status |
|---|---|---|---|---|
| `enrollments` | A facility asking for an audit under a scheme | number (`ENR-YYYY-NNNN`, unique), company_id, facility_id, scheme_code, paying_company_id, lead_id, source (Lead / ExistingClient / ClientLink), status (Draft / Submitted / UnderResearch / Approved / Rejected / OnHold), status_before_hold, hold_reason, submitted_on, owner_id, preferred_from, preferred_to, last_audit_on, buyer_name, report_needed_by, scope_notes | companies, facilities, leads | Built |
| `enrollment_status_history` | Who moved it and when | enrollment_id, from, to, reason, changed_by, changed_at | enrollments | Built |
| `consents` | One person's consent for one purpose, recorded with the application | company_id, enrollment_id, subject_name, purpose (AuditServices / ShareReportWithBrand / Marketing), notice_version, channel, granted_at, ip_address, user_agent, recorded_by (empty when the client ticked the box) | companies, enrollments | Built |
| `enrollment_links` | A one-use link that lets a client fill in the form without an account | token_hash (SHA-256; the token itself is never stored), contact_name, email, scheme_code, expires_at (3, 7 or 14 days), used_at, enrollment_id, created_by | enrollments | Built |
| `enrollment_counters` | The next enrollment number for each year | year, last_number | | Built |

Rules the code enforces:

- Once research starts, the facility, scheme and paying party are fixed. On hold returns to the status it had before.
- One facility can have only one open enrollment for a scheme.
- A client in the EU data region can be enrolled only if its agreement allows transfer outside the EU (NFR-PII-07). The client link refuses EU countries.
- Nothing here is deleted: an enrollment is put on hold or closed by research, and companies, contacts, KYC documents and facilities are edited or replaced.
- The public form is limited to 30 requests a minute for each address (`RateLimiting:PublicFormPermitsPerMinute`).

Still to do here: sending the link by email, telling Operations about a new application, withdrawal of consent and the rest of the consent register (section 4.4), and the source `App` for the customer app.

### 4.6 `research`: Go / No-go

Built inside the Clients module (schema `crm`), because a decision approves or rejects the enrollment and sets the company's risk rating in the same transaction.

| Entity | Purpose | Key fields | Links to | Status |
|---|---|---|---|---|
| `research_files` | The research for one enrollment | number (`RS-YYYY-NNNN`, the enrollment's number), enrollment_id (unique), company_id, status (Open / AwaitingApproval / Decided), decision (Go / GoWithConditions / NoGo), conditions, reason, recorded_by, approved_by, decided_on, return_reason, started_by, started_at | enrollments, companies | Built |
| `research_checks` | One of the six checks | research_file_id, category (LitigationSearch / PollutionBoardNotices / MediaAndNgoReports / PreviousAuditResults / SanctionsAndBlacklist / AuditorConflicts), source, checked_on, finding, severity (None / Low / Medium / High), checked_by, file_id, file_name | research_files, shared.stored_files | Built |

Rules the code enforces:

- Research starts on a submitted enrollment and moves it to Under research. All six checks are needed before a decision.
- The risk rating is not stored: it is the most serious finding (Pending until every check is done, unless one is already Medium or High).
- With a high finding, Operations' decision is only a proposal. A Reviewer approves it, changes it, or returns it with a reason.
- A final Go or Go with conditions approves the enrollment; No-go rejects it. Either way the company's risk becomes the rating.
- Nothing can be recorded while the enrollment is on hold, and checks cannot change after the decision.
- Sales sees the result only. Admin and Reviewer read the findings; only Operations records them.

Still to do here: telling Sales about a No-go and the Reviewer about a high finding (notifications), blocking a new audit when the research is older than 12 months (the list already marks it; the block belongs to scheduling), and showing an auditor the research for their own audits.

### 4.7 `commercial`: quotation and agreement

Built inside the Clients module (schema `crm`, namespace `Commercial`), because a quotation is read from the enrollment, company and facility and is shown on the enrollment.

| Entity | Purpose | Key fields | Links to | Status |
|---|---|---|---|---|
| `business_profile` | The consultancy's own details printed on documents, and the commercial defaults. One row | app_name (shown in the menu, sign-in page and browser tab), logo_file_id, logo_file_name, trading_name, legal_name, gstin, pan, state, phone, email, address, advance_percent, discount_limit_percent, gst_rate_percent, sac_code, lut_number, updated_by | | Built |
| `rate_cards` | Prices for a scheme, region and period | scheme_code, region (India / International), currency, day_rate, report_fee, lodging_per_night, portal_fee, valid_from, valid_to | portals.schemes | Built |
| `rate_card_bands` | Man-days for a facility size | rate_card_id, workers_up_to, man_days | rate_cards | Built |
| `quotations` | The offer to a client. Holds the current revision | number (`QT-<financial year>-NNN`), enrollment_id, company_id, facility_id, scheme_code, currency, tax_treatment (Export / IntraState / InterState), tax_rate_percent, owner_id, revision, quoted_on, valid_until, status (Draft / Sent / Negotiation / Accepted / Rejected), discount_percent, discount_reason, discount_approval (NotNeeded / Needed / Approved), discount_approved_by, sent_at, sent_channel, sent_to, sent_message, rejected_reason, accepted_on | enrollments, companies, facilities | Built |
| `quotation_lines` | A fee line of the current revision | quotation_id, position, item, quantity, rate | quotations | Built |
| `quotation_revisions` | The history: one row per revision | quotation_id, revision, made_at, made_by, note, net_amount | quotations | Built |
| `agreements` | The offer agreement made when a quotation is accepted | number (`AGR-<financial year>-NNN`), quotation_id, company_id, method (ESignature / SignedCopy), signatory_name 👁, agreement_date, advance_percent, status (AwaitingClient / Signed / Withdrawn), terms (JSON snapshot of the wording and figures), signed_on, signed_at, signed_by_name 👁, signed_ip_address, signed_user_agent, signed_file_id, recorded_by, link_token_hash, link_expires_at | quotations, companies, shared.stored_files | Built |
| `document_counters` | The next number for each document series and financial year | series, financial_year, last_number | | Built |
| `agreement_template` | Wording an Admin can edit | scheme_id, version, body | | Planned. The wording is in code as template version 1 and is copied into each agreement |

Rules the code enforces:

- A quotation needs an approved enrollment (Go or Go with conditions), and an enrollment has one live quotation at a time. A new one can be made after a rejection.
- Fees start from the rate card valid on the quotation date for the scheme and region; the size band gives the man-days. Staff can change the lines.
- A client outside India is quoted in US dollars with no tax (export under LUT). In India the tax is CGST and SGST when the client's state is the consultancy's state, otherwise IGST. The treatment and rate are fixed on the quotation when it is made.
- Net and tax are rounded to whole rupees or dollars.
- A discount above the limit in the business details needs an Admin (`quotation.discount.approve`) before the quotation can be sent or accepted. A discount needs a reason.
- Draft quotations are edited in place. A sent quotation is changed by a new revision, which needs a note saying what changed and moves the quotation to Negotiation.
- Expired is not stored: a Sent or Negotiation quotation past its valid-until date is shown as Expired and cannot be accepted until it is revised.
- Accepting creates the agreement and copies the terms into it, so later changes to rate cards or business details do not alter it. The quotation becomes Accepted when the agreement is signed.
- The signing link is stored only as a hash, lasts 30 days, and a new link cancels the old one. The client types their name and confirms authority; the time, IP address and browser are recorded. The link keeps showing the signed agreement afterwards.
- The signed-copy route needs the signed file and the date on it.
- Revising or rejecting a quotation withdraws an agreement that is still waiting for the client. A signed agreement locks the quotation.
- Only a Draft quotation can be discarded, by someone who may edit quotations (`quotation.update`). There is no delete permission.

Still to do here: sending the quotation and the signing link by email or WhatsApp (today "Send" only records it), PDF files (documents print from the browser), creating the audit and the proforma invoice when the agreement is signed (scheduling and billing), an e-sign provider if one is wanted, editable agreement wording, and a configurable travel amount and dollar rate.

### 4.8 `billing`: money from clients

Proformas, payments, credit exceptions and bank accounts are built inside the Clients module (schema `crm`, namespace `Billing`), so the proforma is saved in the same transaction as the signature on the agreement.

| Entity | Purpose | Key fields | Links to | Status |
|---|---|---|---|---|
| `proformas` | Request for the advance, one per signed agreement | number (`PI-<financial year>-NNN`), agreement_id (unique), quotation_id, company_id, client_legal_name, facility_name, scheme_name, currency, total_amount, advance_percent, amount, issued_on, due_on | agreements, quotations, companies | Built |
| `payments` | Money received, with its receipt number | number (`RC-<financial year>-NNN`, the year of the day received), proforma_id, company_id, amount, currency, received_on, mode (Neft / Rtgs / Upi / Cheque / Wire), reference, bank_account (name, copied), advice_file_id, advice_file_name, recorded_by, recorded_at | proformas, shared.stored_files | Built |
| `credit_exceptions` | Permission to schedule before the advance is paid, one per proforma | proforma_id (unique), amount, reason, pay_by, file_id, file_name, approved_by, approved_on | proformas, shared.stored_files | Built |
| `bank_accounts` | The consultancy's own accounts | bank_name, account_name, account_number, ifsc, swift, currency (INR / USD) | | Built |
| `tax_invoices` | The GST invoice, one per proforma | number (`INV-<financial year>-NNN`), proforma_id (unique), subtotal, discount_percent, net_amount, tax_treatment (IntraState / InterState / Export), tax_rate_percent, tax_amount, total_amount, sac_code, lut_number, irn (NotApplicable / Pending / Registered), irn_registered_at, irn_registered_by, issued_on, due_on, created_by, created_at | proformas | Built. The lines are the quotation's lines, which cannot change after acceptance, so there is no `tax_invoice_line` table |
| `credit_notes` | A reduction of an invoice | number (`CN-<financial year>-NNN`), invoice_id, amount (with tax), issued_on, reason (AuditCancelled / AuditRescheduled / LodgingOrTravelNotUsed / BillingError), notes, created_by, created_at | tax_invoices | Built |
| `refund` | Money returned to a client | payment_id, amount, refunded_on, reference | | Planned |

Rules the code enforces:

- A proforma is raised when the agreement is signed, through the client link or by the signed copy. Its total is the agreement's total and its advance is the percentage agreed, in whole rupees or dollars. It is due 7 days later.
- The payment status is not stored: Paid once the advance is received, Part paid, Overdue when nothing has come in by the due date, otherwise Unpaid.
- Finance can change the advance (1 to 100%) and the due date until a payment is received or a credit exception is approved.
- A payment can be a part, and can go beyond the advance up to the whole fee. It cannot be dated in the future, its bank account must be in the proforma's currency, and no two payments share a UTR or reference.
- The audit may be scheduled (`Clearance`) when the advance is received, or when Finance has approved a credit exception with a reason and a pay-by date. Scheduling will read this.
- A credit exception is approved once, and only while the advance is due.
- Receipts keep the name of the bank account they were paid into, so an account can be removed later.
- A tax invoice is raised by Finance from a proforma that is cleared for scheduling (advance received or credit exception approved), once. It copies the figures of the agreement: its total must equal the proforma's total. It is due 15 days later. The number is final: an invoice is never edited or deleted.
- Every payment on the proforma counts against its invoice. The balance is the total less receipts and credit notes, never below zero; anything beyond that is shown as owed back to the client.
- The invoice status is not stored: Paid when the balance is zero, Overdue when a balance remains after the due date, Part paid when something has come in or been credited, otherwise Unpaid.
- A credit note takes an amount off an invoice, with a reason. The credit notes of an invoice cannot add up to more than its total, and a note cannot be dated in the future.
- A rupee invoice starts as Pending for e-invoice registration and Finance marks it Registered once. Export and dollar invoices are NotApplicable. The IRN itself is not stored, because nothing talks to the e-invoice portal yet.
- Outstanding groups the balances by client and currency into not yet due, 1 to 30, 31 to 60, 61 to 90 and over 90 days past the due date.
- Finance records (`billing.create`, `billing.update`). Admin, Sales and Operations read (`billing.read`). Admin keeps the bank accounts (`admin.settings.manage`).

Still to do here: correcting or reversing a payment recorded by mistake, payment reminders and emailing the proforma, the payment gateway link, emailing the invoice, the e-invoice portal (IRN and QR code), refunds, and totals across currencies (the lists total rupees and dollars separately because no exchange rate is kept).

### 4.9 `auditors`: the auditor pool

Built as its own module (`backend/src/Modules/Auditors`, schema `auditors`). It reads companies and schemes through the contracts of the Clients and Portals modules and holds no foreign keys into their schemas.

| Entity | Purpose | Key fields | Status |
|---|---|---|---|
| `audit_firms` | A firm that supplies external auditors | name, city, tax_id, contact_name, phone, email, status (Active / Ended), contract_from, contract_to, contract_file_id, contract_file_name | Built |
| `auditors` | A person who can be allocated. Holds the fee, onboarding and bank details of an external auditor in the same row | user_id (the auditor's login), full_name, employment (FullTime / Freelancer / Contract; full time is internal, the others external), firm_id (contract only), contract_from, contract_to, conduct_version, conduct_accepted_at, base_city, latitude, longitude, phone 👁, email 👁 (unique), languages, regions, status (Onboarding / Active / Ended), fee_basis (PerDay / PerAudit), rate, rate_valid_from, rate_valid_to, protected_pan 🔒, pan_tail, id_file_id, id_file_name, kyc_verified, terms_signed, nda_signed, bank_name, ifsc, protected_account_number 🔒, account_tail, account_length, joined_on, ended_on, end_reason | Built |
| `qualifications` | Approval to audit a scheme | auditor_id, scheme_code, registration_number, valid_from, valid_to, proof_file_id, proof_file_name | Built |
| `cv_entries` | One line of the auditor's CV | auditor_id, kind (Education / Training / Certification / Experience), title, organisation, level, reference, year, from, to, hours, notes, file_id, file_name | Built |
| `past_audits` | An audit done before joining, for the audit history | auditor_id, client, scheme_code, audited_on, man_days, role (Lead auditor / Team auditor / Observer), proof_file_id, proof_file_name | Built |
| `codes_of_conduct` | Each published version of the code of conduct | version (unique), sections (heading and text), in_force_from, published_by | Built |
| `conflict_declarations` | A company the auditor must not audit | auditor_id, company_id, reason, declared_on | Built |
| `availability_periods` | Leave, or days an external auditor has said they can work | auditor_id, kind (Leave / Available), label (the type of leave), from, to | Built |
| `auditor_application` | A person applying to join the pool through the app or website | applicant name 👁, email 👁, phone 👁, schemes, documents, status (Submitted / UnderReview / Approved / Rejected), reviewed_by | Later |

Rules in the code:

- A full-time auditor is Active as soon as they are added. An external auditor (freelancer or contract) stays in Onboarding until four things are true: KYC verified, terms signed, confidentiality agreement signed and bank details on file. The last step to complete makes them Active. No offer may go to anyone who is not Active.
- An external auditor needs a fee basis, a rate, a PAN and bank details. An employee has a man-day cost only, and any firm, PAN, ID document and bank details are dropped if the employment is changed to full time. A contract auditor needs a contract period and may belong to a firm.
- A CV needs at least one education entry, and the last one cannot be removed. A year cannot be in the future.
- Saving an auditor creates or updates their login in Identity (`IAuditorLogins`): an Invited user with the Internal or External Auditor role, whose email must not belong to another user. No invitation goes out until an Admin sends it from Users. Ending the engagement ends the login.
- The code of conduct in force is the latest version. An auditor accepts it by typing their name as it is on record; the version and time are kept on the auditor. Publishing a version needs `admin.settings.manage` and a new version number, and makes every acceptance pending again. Version 1.0 is seeded with draft wording.
- A qualification added on its own needs its proof document. In the add-auditor form the proof is optional, as in the prototype. An auditor may hold more than one for a scheme, for example a renewal. Its status is not stored: Expired after `valid_to`, Expiring in the last 45 days, otherwise Valid. `IsQualifiedFor(scheme, date)` is the check allocation will use.
- Ending an engagement needs a reason and is final: the record can no longer be changed. Nothing is deleted.
- PAN and bank account number are encrypted, shown masked, and shown in full only after a reason is given, which goes to the audit log. Phone and email are masked the same way. Opening the ID document also needs a reason.
- Fees, PAN and the ID document are shown to those who may edit the pool or hold `auditor_pool.kyc.read` or `auditor_pool.bank.read`. Bank details are shown only with one of the last two. Someone who may edit but not see bank details (Admin) saves the form with those fields left out, and the details on file are kept.
- Only external auditors declare availability; an employee is taken as available unless on leave. Periods are not checked for overlap.
- The base city comes from a fixed list that carries its coordinates, so travel distance can be worked out later.
- Office rights need scope All. The auditor roles hold `auditor_pool.read` and `auditor_pool.update` with scope Own: an auditor reads their own record (contact details in full, fee, bank account masked) and may change their contact details, declare a conflict, add a qualification, keep their CV and earlier audits, and add or remove their own dates. Their own dates must start today or later and must not overlap dates of the same kind. Changing or removing a qualification, the fee, onboarding and bank details are for the office.

Still to do here: Excel import, audits done here in the audit history and performance figures (they need the audits module), sending the code of conduct reminder (it is only logged), the qualification expiry alert as a notification (the list and the record show it today), rates per scheme, and tax deduction details for payables.

### 4.10 `scheduling`: audits, dates, offers, visits, review

Built as its own module (`backend/src/Modules/Scheduling`, schema `scheduling`). It reads cleared engagements, sites and closed days from the Clients module (`ISchedulingFeed`), the roster from the Auditors module (`IAuditorRoster`) and scheme names from Portals, all through contracts, and holds no foreign keys into their schemas.

| Entity | Purpose | Key fields | Status |
|---|---|---|---|
| `audits` | One audit to deliver | number (`AUD-YYYY-NNNN`), proforma_id (unique), agreement_id, quotation_id, enrollment_id, company_id, paying_company_id, facility_id, scheme_code, man_days, status (ReadyToSchedule / Scheduled / InProgress / FieldworkDone / UnderReview / Returned / SubmittedOnPortal / ReportReleased / FindingsOpen / Closed / Cancelled), communication (Announced / SemiAnnounced / Unannounced), window_from, window_to, client_confirmed, has_date, auditor_id, assigned_at | Built |
| `audit_schedule_restricted` | The first day on site, apart from the audit so that it can be guarded on its own | audit_id, first_day | Built |
| `audit_schedule_history_restricted` | Changes to the first day, kept out of the general audit log | audit_id, old_day, new_day, changed_by, changed_at | Built |
| `audit_offers` | A request to an auditor to take the audit, or a direct assignment | number (`OF-NNNN`), audit_id, auditor_id, fee, status (Offered / Accepted / Declined / Expired / Withdrawn), sent_on, expires_at, note, sent_by (Email, WhatsApp), reply_channel, reason, conflict_confirmed, responded_at, created_by | Built |
| `allocation_settings` | The single row of rules for allocation and visits | rotation_months (default 24), offer_expiry_hours (default 48), check_in_radius_metres (default 500), updated_by, updated_at | Built |
| `visits` | The auditor's time at the facility, one for each audit | audit_id (unique), auditor_id, check_in_at, check_in_latitude, check_in_longitude, distance_metres, manual, manual_reason, recorded_by, check_out_at, check_out_latitude, check_out_longitude, check_out_distance_metres, check_out_by, check_out_reason | Built |
| `expenses` | What an auditor claims for a visit | number (`EX-NNNN`), audit_id, auditor_id, type (Travel / Food / Lodging), from, to, kilometres, spent_on, amount, description, receipt_file_id, receipt_file_name, status (Submitted / Approved / Rejected), reason, decided_by, decided_at | Built |
| `number_counters` | The next audit, offer and expense number | series, year, last | Built |
| `findings` | A finding followed until the portal shows it as closed | number (`FD-NNNN`), audit_id, reference (unique for the audit), title, severity, raised_on, due_on, status (Open / Submitted / Closed), closed_on, updated_by | Built |
| `payables` | What is owed to an auditor for an audit (section 4.12) | number (`PY-NNNN`), audit_id, auditor_id, fee, expenses, tax_deducted, raised_on, status (Raised / Approved / Paid), approved_by, approved_at, paid_by, paid_on, mode, reference | Built |
| `removed_audits` | Which proformas had an audit that retention removed, so that it is not opened again | proforma_id, number, removed_at | Built |
| `audit_date_proposal` | Dates offered to the client of an announced audit | audit_id, proposed_dates, confirmed_date, confirmed_at | Planned |
| `audit_history` | Each step in the life of an audit, including reschedules and cancellations. Never holds a date | audit_id, kind (ReadyToSchedule / Scheduled / Rescheduled / Reassigned / InProgress / FieldworkDone / UnderReview / Returned / ReviewApproved / SubmittedOnPortal / ReportReleased / Cancelled), detail, requested_by, charge, at | Built |
| `portal_records` | The audit's record and progress on the scheme portal, and the release of its report, one for each audit | audit_id, reference, link, current stage, last_update_on, submission and publication dates, stored report file, release method (secure link / portal notice), hash and expiry of the client link, updated_by, created_at, updated_at | Built |
| `portal_stage_history` | When each portal stage was reached | the portal record, stage, date reached, updated by | Built |
| `internal_reviews` | The Reviewer's check before portal submission, one for each audit | audit_id, reviewer_id, status (InReview / Returned / Approved), sent_at, sent_by, note, draft_file_id, draft_file_name, times_returned, comments, decided_at | Built |

Rules in the code:

- An audit is opened for each proforma whose advance is received in full or which holds an approved credit exception. This happens when the allocation or offers list is read, so no module writes into another. Offers past their expiry are marked Expired at the same moment.
- The first day of a semi-announced or unannounced audit is secret. It is returned only to someone holding `scheduling.date.semi_announced.read` or `scheduling.date.unannounced.read`; everyone else gets the date range of a semi-announced audit and nothing for an unannounced one, and the reasons in the eligibility checks are reduced to "Passed" or "Not passed". Only someone who may see a date may set or replace it, and its value is never written to the audit log.
- Dates cannot be in the past, and for an announced or semi-announced audit cannot fall on days the facility is closed. They cannot be changed while an offer is waiting for a reply.
- Eligibility has six rules, all of which must pass: the code of conduct in force is accepted; qualified for the scheme on every audit day; available (not on leave, no other audit on those days or the day either side, and for an external auditor the days declared as available); no declared conflict with the client or the paying company; no audit for the same client inside the rotation period; onboarding complete and engagement active. Those who pass are ranked by distance from their base city, whether they speak the local language of the facility's state, and cost.
- One offer may be open for an audit at a time; a filtered unique index enforces it. The checks run when an offer is made, when an auditor is assigned directly, and again when the auditor accepts.
- Only the auditor an offer was sent to can answer it, signed in (`offers.respond` with scope Own, `/my-work`). Accepting needs the conflict question answered: with no conflict the audit is booked; with a conflict the offer is declined and the conflict is added to the auditor's record. Declining needs a reason from the list, with details for "Other" and "Conflict of interest". When the checks fail at acceptance the offer is withdrawn with the failed rule as its reason.
- Before accepting, the auditor sees the exact day only of an announced audit, and the date range of the others. Once booked they see the exact day of any audit, with the venue.
- An employee is never paid a fee. An external auditor's fee is their rate for the audit unless another is entered, and is fixed by the offer.
- Opening the message for an offer shows the auditor's phone and email in full, and is written to the audit log as a reveal. The message gives the exact date only for an announced audit.
- Removing an auditor from a scheduled audit needs a reason, withdraws the accepted offer and returns the audit to allocation.
- A scheduled audit can be rescheduled, with who asked (Client / Auditor / Consultancy), a reason and an optional charge. Eligibility runs again for its auditor on the new dates; if it fails, the offer is withdrawn with "Not eligible on the new dates" and the audit returns to allocation.
- An audit can be cancelled until the auditor arrives, with who cancelled (Client / Consultancy / Scheme), a reason and an optional charge. Open and accepted offers are withdrawn. It is final.
- The reason for a reschedule or for removing an auditor may name a secret date. Readers who may not see the date do not see that reason in the history, and for a secret audit it is not written to the offer or the audit log.
- The all-audits list, the audit page and the calendar need `scheduling.read` with scope All (Admin, Sales, Operations, Reviewer). Linked records, offers, research and charges are left out for readers without the right to them. The calendar marks an auditor as busy for the told range of a semi-announced audit and not at all for an unannounced one, because the list already names the auditor and exact days would give the date away.
- An auditor checks in to their own audit on its first day or later (`visits.create` with scope Own), and only once. The distance from the facility pin to the phone is stored in metres; beyond `check_in_radius_metres` the visit is flagged, not refused. A facility without a pin gives no distance.
- Checking in makes the audit InProgress. From then on its first day is open to everyone who can see the audit, whatever the communication type. Checking out (`visits.update`, scope Own) makes it FieldworkDone. An auditor cannot be removed from an audit once they have arrived.
- Operations (`visits.update` with scope All) confirm a visit for an auditor without signal: arrival date and time, not in the future, and a reason. The first day of the audit moves to the arrival date, and the move is kept in the restricted history. They can also end the visit for the auditor, with a reason.
- An expense is claimed by the auditor of the audit, after they have arrived, with a receipt (PDF, JPG or PNG, up to 10 MB), a date that is not in the future and an amount of at least 1. Travel also needs the two places, and may give the distance. Operations (`expenses.approve`) approve or reject; a decision is final, a rejection needs a reason, and the auditor claims again. Approving several skips those already decided.
- The visits list needs `visits.read` with scope All (Admin, Operations, Reviewer) and the expenses list `expenses.read` with scope All (Admin, Operations, Finance). An auditor sees only their own visits, claims and receipts; another auditor's audit does not exist for them.
- After fieldwork, and again after a return, the auditor of the audit or Operations (`portal.update`, scope Own or All) save the portal reference and link. The link must be a web address without a user name or password in it. The reference is needed before the audit can be sent for review.
- Sending names an active Reviewer who is not the auditor of the audit, with an optional note and draft report (PDF, JPG or PNG, up to 10 MB), and makes the audit UnderReview. A scheme with `review_required` off is not sent.
- Any Reviewer (`review.approve`) may decide, not only the one named, except the auditor of the audit. Approving needs all five quality checks. Returning needs a reason and makes the audit Returned. An approved audit stays UnderReview until its submission on the portal is recorded.
- A returned audit is sent again on the same review. The earlier draft is no longer linked; earlier rounds are in the history.
- The review list needs `review.read` with scope All (Admin, Operations, Reviewer). An auditor sees the review of their own audits. Readers of the history without `review.read` see that an audit was sent, returned or approved, but not the names or words in those entries.
- The stage on the portal is moved by hand by the auditor of the audit or Operations. The submission needs a reference and, where the scheme needs a review, its approval. It makes the audit SubmittedOnPortal and moves the record to the second-to-last stage.
- Operations release a submitted report, which makes the audit ReportReleased and moves the record to the last stage. A secure link needs a stored copy of the report, which only a scheme with `stores_report` allows; a portal notice does not.
- The client link is a random token. Only its SHA-256 is stored, it works for 14 days, and a new link ends the earlier one. Each opening of the stored report by staff is logged.
- An audit is late when it is after fieldwork, not released, and its last portal update is older than the scheme's `late_after_days`.
- Sales see the portal record, its reference and the details of the submission only after release. An auditor sees only the records of their own audits. Finance has no right to them.
- Findings are added by the auditor of the audit or Operations once the report is released, with a severity of the scheme and a due date not before the report. The first one makes the audit FindingsOpen. The status is copied from the portal by hand; a closed finding can be opened again until the audit is closed. Overdue is worked out from the due date and is not stored.
- Operations close an audit whose report is released and whose findings, if any, are all closed. It is final. Closing several findings at once and reminders are for Operations.
- A portal record keeps the stages it started with when the scheme's stages are changed later.
- Rotation and overlapping days count audits that are in progress or done, not only those still scheduled.
- Rights need scope All. `scheduling.update` sets dates, `offers.create` offers and assigns, `offers.update` reminds, withdraws and removes. Admin holds only the read rights. The Allocation and Offers screens need `offers.read`, which Sales, Finance and the Reviewer do not hold.

Still to do here: the client's date confirmation link, notifications for offers and replies, expiry on a timer, billing the charge of a reschedule or cancellation, a selfie at check-in, emailing the client link and portal reminders (a reminder is only logged), late reminders on a timer, sending reminders about findings, and a separate database role for the restricted tables.

### 4.11 `portals`: schemes and tracking

The scheme catalogue is one table, `schemes` (schema `portals`), filled by the seed with SMETA, Higg FEM and SLCP. Admin (`schemes.manage`) add and change schemes on the screen *Schemes and portals*. The progress of each audit and its findings are kept in `scheduling` (section 4.10).

| Entity | Purpose | Key fields | Status |
|---|---|---|---|
| `schemes` | An audit standard | code, name, portal_name, portal_url, facility_id_label, qualification, review_required, stages (in order, at least two), late_after_days, stores_report, severities (name and usual days to close, most serious first), status, sort_order | Built |

- Audits already on the portal keep their stages. The other settings apply to them at once.
- A severity taken off a scheme stays on the findings that have it.

Whether findings also hold evidence files and internal review holds checked documents depends on the open question in section 6.

### 4.12 `payables`: money to auditors

Built inside the Scheduling module as the table `payables` (section 4.10), because it is made from the accepted offer, the visit and the expenses. Expenses are single claims (`expenses`), not grouped.

- A payable is raised for each audit after fieldwork, when a list that needs it is read. The fee is that of the accepted offer, and zero for an employee.
- Operations (`payables.approve`) approve it once every claim is decided. Approval fixes the expenses, and the audit takes no claims after that. When nothing is owed the payable is settled at once.
- Finance (`payables.update`) record the payment made at the bank: tax deducted (10% of the fee is suggested), date, mode and reference.
- An auditor sees their own payables (`payables.read`, scope Own). An employee sees expenses only.
- The margin of each audit needs `billing.margin.read` (Admin, Finance). It is blank for a client billed in dollars, because no exchange rate is kept.

### 4.13 `notifications`, `auditlog`, `reporting`

| Entity | Purpose | Key fields | Status |
|---|---|---|---|
| `administration.message_templates` | The wording of the message for one event | key, event_name, sent_to, date_rule (Internal / NoDate / AnnouncedOnly / WindowOnly), channels (In-app, Email, WhatsApp), subject, body, enabled, updated_at | Built; nothing is sent yet |
| `notifications.notification` | An item in a user's in-app inbox | user_id, event, title, link, read_at | Planned |
| `notifications.outbound_message` | An email or WhatsApp message and its delivery | event, channel, audience (Client / Sales / Auditor…), recipient 👁, status, attempts, sent_at, blocked_reason | Planned |
| `notifications.device_registration` | A phone that receives push messages | user_id, platform, push_token | Later |
| `shared.audit_entries` | Log of every change, reveal and file view. Rows are only added | number, actor_id, action, entity_type, entity_id, entity_name, detail, reason, ip_address, occurred_at, previous_hash, hash | Built; without before and after values |
| `auditlog.file_access` | Every view or download of a protected file | | Built as entries in `shared.audit_entries` |
| `<module>.outbox_message` | Integration events waiting to be published | type, payload, occurred_at, processed_at | Planned |
| `reporting.*` | Read models for dashboards, rebuilt from events | | Not needed so far: reports are worked out from the lists of each module |

- Each log entry holds a fingerprint (SHA-256) of itself and of the entry before it. *Check the log* reads the whole chain and names the first entry that does not fit. Someone with full access to the database could still rebuild the chain, so a copy outside it is needed for stronger proof.
- Retention removes the oldest entries only, so the chain may start later than number 1.
- Sign-ins and account changes come from `identity.security_events`. The screen shows both lists together, for the dates chosen and at most 2,000 entries; the check covers `audit_entries` only.
- A template may use only the fields its date rule allows, in the subject as well as the body.

---

## 5. Customer and auditor onboarding through the app and website

This is out of scope for now, but the model above already allows for it:

- **One API for every client.** The web application, a mobile app and partner systems all call the same versioned API (`/api/v1`) with bearer tokens. A client states what it is in the `X-Client-Type` header (`web`, `mobile`, `api`), and that is recorded on the session.
- **Mobile sign-in works today.** The sign-in, two-factor, remember-device and refresh endpoints return tokens in the response body. A mobile app keeps the refresh token and the device token in the phone's secure storage.
- **Customer self-registration.** Add a public endpoint that creates a `user` of type Customer and a Draft `enrollment` with source `App`, after the email address is verified and consent is recorded. The customer's `contact` row gets the `user_id`.
- **Auditor self-application.** Add `auditor_application`. When Operations approves it, the system creates the `auditor` (status Onboarding) and invites the `user` with the External Auditor role, which requires two-factor authentication.
- **Partner systems.** Add `api_client` with scoped client credentials when a third party needs access. No user type or role has to change.

## 6. Questions that change the entities

| # | Question | Effect |
|---|---|---|
| 1 | For internal review this is settled: the second prototype has five quality checks and one optional draft report, and no check of single documents. Still open for findings: the first UI prototype lets an auditor upload finding evidence and lets a reviewer check uploaded documents one by one. The SRS says both stay on the portal. Which is right? | If the prototype is right, add `finding_evidence` and `review_document` (each with a `file_id`, a status and who checked it) |
| 2 | Settled: the second prototype (`docs/html/Blue_Planet_Audit_CRM.html`) is followed. It has no delete, and Admin reads most modules, edits enrollments and the auditor pool, and runs administration | The seeded permission matrix |
| 3 | Will one customer login act for several companies (for example a brand that pays for many factories)? | If yes, `contact.user_id` becomes a `customer_membership` table (user, company, role) |
| 4 | Will the consultancy also advise the factories it audits (D3)? | If yes, add `advisory_engagement` and an eligibility rule that blocks auditing an advised facility |

## 7. Suggested build order

1. `shared` (numbering, reference data, files) and `auditlog`, because every later module depends on them.
2. `crm`, `consent`, `enrollment`, `research`: SRS phase 1, first half.
3. `commercial`, `billing`: SRS phase 1, second half.
4. `auditors`, `scheduling`: SRS phase 2.
5. `portals`, `payables`, `notifications`, `reporting`: SRS phase 3.
