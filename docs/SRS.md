# Audit Consultancy CRM: Software Requirements Specification

Version 2.0 (Draft), 2026-12-26
Based on: [Higg FEM Audit Management System SRS v1.0](Higg-FEM-Audit-Management-System-SRS.pdf) (Nov 11, 2026)
Related: [Application architecture](ARCHITECTURE.md)

**What changed from v1.0:** audits are now performed on scheme portals such as Sedex, not in this system. The system is a CRM for the consultancy that manages clients, allocates internal and external auditors, and tracks each audit to closure.

**How to read the requirement tables**
- Priority: **M** = must have for launch, **S** = should have, **C** = could have later.
- Change: **Same** = as in v1.0, **Changed** = reworded or reduced, **New** = added in v2.0.
- IDs from v1.0 are kept. Removed requirements are listed in [Appendix A](#appendix-a-requirements-removed-from-v10), and their IDs are not reused.

---

## 1. Introduction

### 1.1 Purpose

This SRS defines what the CRM must do to run the consultancy's audit business: leads and enrollment, client research, commercial agreement, billing, auditor allocation, audit tracking, and payment of external auditors. It is the baseline for design, development, testing and client sign-off.

### 1.2 Scope

In scope for version 1:

- Leads, follow-ups and client enrollment, with KYC documents and data-processing consent
- Client research (litigation, complaints, prior audits, conflict of interest) with a Go / No-go decision
- Quotation with revisions, and offer agreement
- Proforma invoice, payment collection and original tax invoice
- Pool of internal and external auditors, with qualifications, availability and terms
- Auditor allocation and date confirmation for announced, semi-announced and unannounced audits
- Visit confirmation and auditor expenses
- Tracking of each audit's progress, reference, report and findings on the scheme portal
- Internal review and report release
- External auditor fees
- Role-based access, PII protection, consent management, KYC encryption and geo-replicated backups
- Multiple audit schemes, set up by Admin

Out of scope for version 1:

- Performing the audit: questionnaires, answers, evidence, scoring and report writing, which happen on the scheme portal
- Automatic data exchange with scheme portals
- Native or offline mobile app
- Payroll for internal auditors

### 1.3 Definitions

| Term | Meaning |
|---|---|
| Scheme | An audit standard or programme the consultancy works with, such as Sedex or Higg FEM |
| Portal | The scheme's own system where the audit is performed and recorded, such as Sedex or Worldly |
| Higg FEM | Higg Facility Environmental Module: a facility-level environmental assessment |
| Company | The legal entity that owns one or more facilities |
| Facility | The factory being audited |
| Paying party | Whoever pays for the audit: the facility's company or a brand |
| Client | The company, facility or paying party the consultancy deals with |
| Internal auditor | An auditor employed by the consultancy |
| External auditor | A freelance auditor, or one supplied by an audit firm |
| Offer | A request to an auditor to take an audit, which they accept or decline |
| Announced audit | Exact date agreed with and shared with the client in advance |
| Semi-announced audit | Client is told a window (for example 3 weeks); the exact day is not disclosed |
| Unannounced audit | No date is shared; the client learns of the audit on arrival |
| Finding | A non-conformity recorded on the portal and tracked in the CRM |
| CAP | Corrective Action Plan: the factory's fix for a finding, submitted on the portal |
| Payable | An amount owed to an auditor for fees or expenses |
| PII | Personally identifiable information (names, phone numbers, ID documents) |
| KYC | Know Your Customer: documents that prove legal identity |
| DPDP Act | India's Digital Personal Data Protection Act, 2023 |
| GDPR | EU General Data Protection Regulation |

### 1.4 References

- Rules of each scheme at launch, including auditor qualification and report-sharing terms (to be confirmed by Admin before go-live)
- Digital Personal Data Protection Act, 2023 (India)
- EU General Data Protection Regulation 2016/679

### 1.5 Assumptions

These defaults apply until the open issues in section 6.5 are answered:

1. The system is a web application for all roles. Auditors use it in a phone or desktop browser.
2. The CRM serves one consultancy.
3. The CRM is independent of Electemb CRM and owns quotations, proformas, invoices and receipts (confirmed).
4. Auditors do the audit work on the portal and enter its status, reference and findings in the CRM by hand. Operations can also update them.
5. Payment of the advance (or the full fee) is required before an audit can be scheduled.
6. Advising factories is not part of phase 1. The customer has yet to decide whether it will be offered later.
7. External auditors sign in to the CRM themselves (confirmed).
8. The CRM records payments to external auditors but does not make them (confirmed).

---

## 2. Overall description

### 2.1 Product perspective

The CRM is the consultancy's system of record for clients, auditors, allocation and billing. The scheme portal is the system of record for the audit itself. The two are linked by the portal reference stored on each audit.

### 2.2 End-to-end workflow

| Stage | Owner | Where | Exceptions |
|---|---|---|---|
| 1. Lead and follow-up | Sales & Marketing | CRM | |
| 2. Enrollment, KYC and consent | Sales & Marketing | CRM | |
| 3. Client research | Operations, Reviewer | CRM | No-go closes the enrollment and notifies Sales |
| 4. Quotation and offer agreement | Sales & Marketing | CRM | |
| 5. Proforma invoice | Finance | CRM | |
| 6. Payment collected | Finance | CRM | Unpaid audits stay in Awaiting payment |
| 7. Original tax invoice shared | Finance | CRM | |
| 8. Auditor allocated and date confirmed | Operations | CRM | Announced: date shared. Semi-announced: window shared. Unannounced: no notice |
| 9. Visit confirmed | Auditor | CRM | |
| 10. Audit performed | Auditor | **Portal** | |
| 11. Internal review, if the scheme requires it | Reviewer | CRM | Can be returned to the auditor |
| 12. Submission and report tracked | Auditor, Operations | **Portal**, tracked in CRM | |
| 13. Findings followed up and closed | Operations | **Portal**, tracked in CRM | Overdue findings are escalated |
| 14. External auditor fees and expenses settled | Operations, Finance | CRM | |

### 2.3 User roles

| Role | Responsibility |
|---|---|
| Admin | Users and roles, schemes, masters, settings, data-protection requests |
| Sales & Marketing | Leads, enrollment, client communication, quotation, agreement, negotiation |
| Operations | Client research, auditor pool, allocation, scheduling, portal and findings tracking |
| Finance | Proforma, payment collection, tax invoice, refunds, auditor payables |
| Reviewer | Internal review, approval of high-risk research |
| Internal Auditor | Own audits: offers, visits, portal updates, expenses |
| External Auditor | As Internal Auditor, plus own terms, documents and fees |

Clients have no account. They use secure links limited to a single purpose.

### 2.4 Permission matrix

C = create, R = read, U = update, A = approve, — = no access. "Own" means records assigned to or owned by that user.

| Module | Admin | Sales | Operations | Finance | Reviewer | Internal Auditor | External Auditor |
|---|---|---|---|---|---|---|---|
| Leads and follow-ups | R | CRU | R | — | — | — | — |
| Enrollment and KYC | RU | CRU | R | R | R | — | — |
| Client research | R | R (result only) | CRU | — | RA | R (own audits) | — |
| Quotation and agreement | R | CRU | R | R | — | — | — |
| Proforma, payment, invoice | R | R | R | CRU | — | — | — |
| Auditor pool | RU | — | CRU | R (terms and bank details) | R | RU (own) | RU (own) |
| Scheduling and allocation | R (secret dates hidden) | R (secret dates hidden) | CRU | — | R (unannounced dates hidden) | R (own) | R (own) |
| Offers | R | — | CRU | — | — | R, accept or decline (own) | R, accept or decline (own) |
| Visit and expenses | R | — | RUA | R (expenses) | R (visit) | CRU (own) | CRU (own) |
| Portal and findings tracking | R | R (after release) | CRU | — | R | RU (own) | RU (own) |
| Internal review | R | — | R | — | RA | R (own) | R (own) |
| Report release | R | R (after release) | CRU | — | R | R (own) | R (own) |
| Auditor payables | R | — | RA | CRU | — | R (own) | R (own) |
| Schemes, users, roles, settings | CRU | — | R (schemes) | — | R (schemes) | — | — |
| Audit log | R | — | — | — | R | — | — |

- KYC documents and PII are masked for every role except Admin and the owning Sales user. A full view needs a logged reason.
- Operations sees external auditor KYC, and Finance sees auditor bank details, each with a logged reason.
- Assigned auditors see the site contact needed for the visit. For secret audits, they are reminded not to contact the site.
- External auditors never see client pricing, research findings or other auditors.

### 2.5 Operating environment

- Web: latest two versions of Chrome, Edge, Safari and Firefox; usable from 360 px phone width
- Auditor pages: Android and iOS phone browsers, with location access for check-in
- Hosting: cloud, primary region India with a secondary region for replicated backups
- Languages: English at launch; screens built for translation (Tamil, Hindi, Bengali, Vietnamese later)

### 2.6 Design and regulatory constraints

- ElectEmb design system: navy #1B2B4B / teal #0DBFB0, IBM Plex Sans, white-label (client branding only on client-facing output)
- Auditor independence: an auditor cannot audit a client where they have a declared conflict of interest, or one they audited within the rotation period set by Admin
- Unannounced audit dates must never reach the client, Sales or client-facing messages before check-in
- Indian GST rules apply to proforma and tax invoices; export clients may be billed in USD
- Portal passwords are never stored in the CRM
- Portal reports are stored only where the scheme's terms allow it

---

## 3. Functional requirements

### 3.1 Leads and follow-ups (Sales & Marketing)

| ID | Requirement | Priority | Change |
|---|---|---|---|
| FR-LED-01 | Record leads with source, contact, scheme of interest, owner and stage | M | New |
| FR-LED-02 | Log calls, meetings and notes, and set follow-up dates with reminders | M | New |
| FR-LED-03 | Convert a lead to an enrollment without re-entering data | M | New |
| FR-LED-04 | Import leads and existing clients from Excel | S | New |

Consent rules (FR-ENR-05) apply to personal data in leads too.

### 3.2 Enrollment application (Sales & Marketing)

| ID | Requirement | Priority | Change |
|---|---|---|---|
| FR-ENR-01 | Create an enrollment from a lead, an existing customer, or a public enrollment link sent to the client | M | Same |
| FR-ENR-02 | Capture scheme and facility details: legal name, trade name, address, GPS pin, GSTIN/tax ID, country, facility type, products, employee count, production processes, wastewater treatment on site (Y/N), and the facility ID on each scheme portal | M | Changed |
| FR-ENR-03 | Capture contacts: facility head, EHS manager, billing contact; brand/paying party if different | M | Same |
| FR-ENR-04 | Upload KYC documents: incorporation certificate, GST/tax registration, PAN, authorised signatory ID, environmental permits; each with type, number, expiry date | M | Same |
| FR-ENR-05 | Record consent before saving PII: purpose, version of the privacy notice, consenting person, timestamp, IP/device (see section 5.2) | M | Same |
| FR-ENR-06 | Detect duplicates. A matching GSTIN/tax ID offers to add a facility to the existing company. A matching portal facility ID is rejected, with an offer to open the existing facility | M | Changed |
| FR-ENR-07 | Statuses: Draft → Submitted → Under research → Approved / Rejected / On hold | M | Same |
| FR-ENR-08 | Alert Sales 30 days before a KYC document or permit expires | S | Same |

### 3.3 Client research (Operations, Reviewer)

| ID | Requirement | Priority | Change |
|---|---|---|---|
| FR-RES-01 | A research checklist per enrollment: litigation search, pollution-board notices and complaints, media/NGO reports, previous audit results, sanctions and blacklist check, known auditor conflicts of interest | M | Changed |
| FR-RES-02 | Each item records source (URL or document), date checked, finding, and severity (None / Low / Medium / High) | M | Same |
| FR-RES-03 | System calculates a risk rating from the item severities; any High item requires Reviewer approval | M | Same |
| FR-RES-04 | Decision: Go, Go with conditions (conditions text), or No-go (reason); No-go closes the enrollment and notifies Sales | M | Same |
| FR-RES-05 | Research older than 12 months must be redone before a new audit for the same client | S | Same |

### 3.4 Quotation and offer agreement (Sales & Marketing)

| ID | Requirement | Priority | Change |
|---|---|---|---|
| FR-QT-01 | Quotation available only after a Go decision | M | Same |
| FR-QT-02 | Fee built from a rate card per scheme: man-days (by facility size and processes), travel, lodging, report fee, portal fees if any; manual discount with reason | M | Changed |
| FR-QT-03 | Negotiation: revisions v1, v2… with change history and comments; discount above the Admin limit needs approval | M | Same |
| FR-QT-04 | Offer agreement generated from a template with the accepted quote, scope, scheme, cancellation and rescheduling charges, confidentiality and data-processing terms | M | Changed |
| FR-QT-05 | Client accepts by e-signature or signed upload; agreement locks once accepted | M | Same |
| FR-QT-06 | Send quote and agreement by email and WhatsApp with a tracked link | S | Same |

### 3.5 Proforma, payment and tax invoice (Finance)

| ID | Requirement | Priority | Change |
|---|---|---|---|
| FR-FIN-01 | Create a proforma from the accepted agreement with advance % (default 100%, editable) | M | Same |
| FR-FIN-02 | Record payments: amount, date, mode (NEFT, RTGS, UPI, cheque, wire), reference/UTR, bank; part payments allowed | M | Same |
| FR-FIN-03 | Audit becomes schedulable only when the required advance is received, unless Finance records an approved credit exception | M | Same |
| FR-FIN-04 | Generate the original GST tax invoice (CGST+SGST or IGST by place of supply; export without tax under LUT) and share it with the client by email | M | Same |
| FR-FIN-05 | Adjust advances against the invoice; show balance due and ageing | M | Same |
| FR-FIN-06 | Cancellation and rescheduling fees and credit notes per the agreement | S | Same |
| FR-FIN-07 | Payment gateway link on the proforma | C | Same |

### 3.6 Auditor pool (Operations)

| ID | Requirement | Priority | Change |
|---|---|---|---|
| FR-ADR-01 | Maintain one pool of internal and external auditors: type, audit firm if any, base location, languages, regions, status | M | New |
| FR-ADR-02 | Record qualifications per scheme: registration number, validity dates, proof document | M | New |
| FR-ADR-03 | Alert Operations and the auditor before a qualification expires; expired auditors cannot be allocated | M | New |
| FR-ADR-04 | Onboard external auditors with KYC, signed terms, confidentiality agreement and bank details; no offers until complete | M | New |
| FR-ADR-05 | Record external auditor fees by scheme, per day or per audit, with validity dates | M | New |
| FR-ADR-06 | Auditors declare conflicts of interest and available dates themselves | M | New |
| FR-ADR-07 | End an engagement: access stops at once, history is kept | M | New |
| FR-ADR-08 | Record performance per auditor: on-time submission, returns from review, declined offers | S | New |

### 3.7 Scheduling and allocation (Operations)

| ID | Requirement | Priority | Change |
|---|---|---|---|
| FR-SCH-01 | Select communication type: Announced, Semi-announced or Unannounced | M | Same |
| FR-SCH-02 | Announced: propose dates, client confirms; confirmed date shown to client | M | Same |
| FR-SCH-03 | Semi-announced: set a window (start and end); only the window is sent to the client; the exact day is visible to Operations, the assigned auditor and Reviewer only | M | Same |
| FR-SCH-04 | Unannounced: exact date visible to Operations and the assigned auditor only; no client or Sales notification; client sees the audit only after check-in | M | Same |
| FR-SCH-05 | Auditor calendar with leave, declared availability, existing audits, travel days and qualifications (scheme, languages, region) | M | Changed |
| FR-SCH-06 | Suggest eligible auditors, internal and external: qualified for the scheme on the audit date, available, no conflict of interest, rotation rule met, onboarding complete; ranked by distance, language and cost | M | Changed |
| FR-SCH-07 | Send an offer that the auditor accepts or declines; decline requires a reason and returns the audit to Operations; unanswered offers expire after a period set by Admin | M | Changed |
| FR-SCH-08 | Reschedule and cancel with reason; charges passed to Finance per agreement | M | Same |
| FR-SCH-09 | Blackout dates per client (holidays, shutdowns) captured for announced and semi-announced audits | S | Same |
| FR-SCH-10 | An offer shows client, location, scheme, man-days and fee. For semi-announced and unannounced audits it shows a date range; the exact date appears only after acceptance | M | New |
| FR-SCH-11 | Repeat the conflict check when an offer is sent and when it is accepted | M | New |
| FR-SCH-12 | Reassign an audit; the previous auditor loses access at once | M | New |

### 3.8 Visit and expenses (Auditor)

| ID | Requirement | Priority | Change |
|---|---|---|---|
| FR-VIS-01 | Check in from a phone browser with GPS location and timestamp; flag if more than 500 m from the facility pin; selfie optional, off by default | M | Changed |
| FR-VIS-02 | Check out with the same capture; total time on site calculated | M | Changed |
| FR-VIS-05 | Travel log: start, arrival, kilometres or tickets, expenses with receipts for reimbursement | S | Same |
| FR-VIS-07 | Operations can confirm a visit manually with a reason when check-in is not possible | M | New |

### 3.9 Portal tracking (Operations, Auditor)

| ID | Requirement | Priority | Change |
|---|---|---|---|
| FR-PRT-01 | Admin sets up schemes: name, portal, required qualification, internal review required (Y/N), finding severities and default due days | M | New |
| FR-PRT-02 | Record the portal reference and link on each audit | M | New |
| FR-PRT-03 | Track portal stage with dates and history; remind the auditor and Operations when a stage is late | M | New |
| FR-PRT-04 | Store a copy of the portal report where the scheme allows it | S | New |
| FR-PRT-05 | Update status automatically through a portal API or file import, if available | C | New |

### 3.10 Findings tracker (Operations, Auditor)

| ID | Requirement | Priority | Change |
|---|---|---|---|
| FR-NC-01 | Record each portal finding: portal reference, short title, severity, due date | M | Changed |
| FR-NC-04 | Statuses: Open → Submitted → Closed, or Overdue | M | Changed |
| FR-CAP-03 | Default target days by severity, set by Admin per scheme | M | Changed |
| FR-CAP-05 | Reminders to the facility at 7 days before and on the target date; overdue escalation to Operations | M | Same |

### 3.11 Internal review and release (Reviewer, Operations)

| ID | Requirement | Priority | Change |
|---|---|---|---|
| FR-REV-01 | Auditor submits the audit for internal review when the scheme requires it | M | Changed |
| FR-REV-02 | Reviewer checks the audit on the portal or from the draft report, then approves or returns it with reasons | M | Changed |
| FR-REV-03 | Reviewer cannot be the same person as the auditor | M | Same |
| FR-REV-05 | Release to the client by secure link to the stored report, or by notice that it is on the portal; Sales and the client are notified | M | Changed |
| FR-REV-06 | Record the portal submission date and reference | M | Changed |

### 3.12 Auditor payables (Operations, Finance)

| ID | Requirement | Priority | Change |
|---|---|---|---|
| FR-PAY-01 | Fix the external auditor's fee when the offer is accepted, and raise the payable after fieldwork | M | New |
| FR-PAY-02 | Add approved expenses for internal and external auditors | M | New |
| FR-PAY-03 | Operations approves; Finance records tax deducted, payment date and reference | M | New |
| FR-PAY-04 | External auditors see the status of their own payments | S | New |
| FR-PAY-05 | Show margin per audit to Admin and Finance only | S | New |

### 3.13 Notifications

| Event | Who is notified | Channel | Change |
|---|---|---|---|
| Follow-up due | Sales | In-app, email | New |
| Enrollment submitted | Operations | In-app, email | Same |
| Research High finding | Reviewer | In-app, email | Same |
| Quote sent / accepted | Sales, client | Email, WhatsApp | Same |
| Payment received | Sales, Operations | In-app | Same |
| Offer sent | Auditor | In-app, email, WhatsApp | Changed |
| Offer accepted / declined / expired | Operations | In-app, email | New |
| Audit date confirmed (announced only) | Client | Email, WhatsApp | Same |
| Semi-announced window | Client | Email (window only) | Same |
| Qualification expiring | Auditor, Operations | In-app, email | New |
| Portal stage late | Auditor, Operations | In-app, email | New |
| Audit returned / approved | Auditor, Operations | In-app, email | Changed |
| Report released | Sales, client | Email | New |
| Finding due / overdue | Facility, Operations | Email, WhatsApp | Changed |
| Payable approved / paid | Auditor | In-app, email | New |

No notification for an unannounced audit is ever sent to the client or Sales before check-in.

---

## 4. Data model

### 4.1 Key entities

| Entity | Key fields | Links to | Change |
|---|---|---|---|
| Lead | source, contact, scheme, owner, stage, next follow-up | Activities, Enrollment | New |
| Company | legal_name, tax_id, country, risk_rating, data_region | Facilities, Contacts, KYC | Changed |
| Facility | address, geo_pin, processes, portal facility IDs | Company, Enrollments | Changed |
| Contact | name, role, mobile, email, consent_id | Company, Facility | Same |
| KYC document | doc_type, doc_number (encrypted), file_ref (encrypted), issue/expiry date, verified_by, verified_at | Company, Auditor | Changed |
| Consent record | subject, purpose, notice_version, granted_at, channel, ip/device, withdrawn_at | Contact, Company, Auditor | Changed |
| Scheme | name, portal, required qualification, review required, due-day defaults | Enrollments, Audits | New |
| Enrollment | enrollment_no, scheme, scope, status, submitted_at | Facility, Research, Quotation | Changed |
| Research item | category, source, finding, severity, checked_by, checked_at | Enrollment | Same |
| Quotation / Agreement | quote_no, revision, fee lines, discount, total, agreement_ref, accepted_at | Enrollment, Proforma | Same |
| Proforma / Invoice / Receipt | doc_no, amounts, tax, status, payment refs | Quotation, Audit | Same |
| Auditor | type, firm, base location, languages, conflicts declared, status | User, Qualifications, Offers | Changed |
| Auditor qualification | scheme, registration number, validity, proof | Auditor | New |
| Auditor terms | fee basis, rate, currency, agreement file, validity | Auditor | New |
| Audit | audit_no, scheme, communication_type, window_start/end, planned_date (restricted), auditor_ids, reviewer_id, status | Enrollment, Offers, Visit | Changed |
| Audit offer | auditor, fee, status, conflict declaration, expiry | Audit, Auditor | New |
| Visit | check_in/out time, GPS, distance_from_pin, manual confirmation reason | Audit | Changed |
| Portal record | reference, link, stage, submission and publication dates, report file | Audit | New |
| Finding | portal reference, title, severity, due_date, status | Audit | Changed |
| Review | reviewer, comments, decision, decided_at | Audit | Same |
| Payable | fee, expenses, tax, status, payment reference | Audit, Auditor | New |
| Audit log | actor, action, entity, before/after values, time, IP | All | Changed |

### 4.2 Status lifecycles

| Object | Statuses in order |
|---|---|
| Lead | New → Contacted → Qualified → Converted / Lost |
| Enrollment | Draft → Submitted → Under research → Approved / Rejected / On hold |
| Quotation | Draft → Sent → Negotiation → Accepted / Rejected / Expired |
| Audit offer | Offered → Accepted / Declined / Expired / Withdrawn |
| Audit | Awaiting payment → Ready to schedule → Scheduled → In progress → Fieldwork done → Under review → Submitted on portal → Report released → Findings open → Closed (or Returned, Cancelled) |
| Finding | Open → Submitted → Closed / Overdue |
| Payable | Raised → Approved → Paid |
| Consent | Granted → Withdrawn / Expired |

*Under review* is skipped when the scheme needs no internal review. *Findings open* is skipped when there are no findings.

### 4.3 Numbering

ENR-YYYY-NNNN, QT-YYYY-YY-NNN, PI-YYYY-YY-NNN, INV-YYYY-YY-NNN, RC-YYYY-YY-NNN, AUD-YYYY-NNNN. Financial-year example: INV-2026-27-015. NC-AUD-NN is dropped because findings use the portal's reference.

---

## 5. Non-functional requirements

### 5.1 Security and access

| ID | Requirement | Change |
|---|---|---|
| NFR-SEC-01 | Role-based access control as in section 2.4, enforced on the server for every API call, not only in the UI | Same |
| NFR-SEC-02 | Login with email and password (minimum 12 characters) plus mandatory two-factor authentication for Admin, Finance, Reviewer, Operations and External Auditors; optional SSO (Google / Microsoft) | Changed |
| NFR-SEC-03 | Session timeout after 30 minutes idle | Changed |
| NFR-SEC-04 | All traffic over TLS 1.2 or higher; HSTS enabled | Same |
| NFR-SEC-05 | Field-level restriction: secret audit dates and research findings are hidden in API responses, exports and the audit log for roles without access | Changed |
| NFR-SEC-06 | Annual third-party penetration test and OWASP Top 10 checks before each major release | Same |

### 5.2 PII handling and consent (global market)

The system must meet India's DPDP Act 2023 and the EU GDPR, because facilities and brands are in India and buyers are often in the EU.

| ID | Requirement | Change |
|---|---|---|
| NFR-PII-01 | Consent captured before any personal data is stored: clear purpose, privacy notice version, language, timestamp, consenting person and channel | Same |
| NFR-PII-02 | Separate consent for optional uses (marketing, sharing reports with named brands) | Same |
| NFR-PII-03 | Consent can be withdrawn through a secure client link; withdrawal stops further processing for that purpose | Changed |
| NFR-PII-04 | Data subject requests handled by Admin: access (export), correction, deletion, with a 30-day deadline tracker | Same |
| NFR-PII-05 | Data minimisation: worker names and interview records are not stored in the CRM | Changed |
| NFR-PII-06 | Retention rules per data type (for example audit records 7 years, selfies and GPS 2 years); automatic deletion or anonymisation at expiry | Same |
| NFR-PII-07 | Data region chosen per client (India, EU, other); data for an EU client stays in the EU region unless the agreement allows transfer. Until an EU region is live, such clients cannot be enrolled without that agreement | Changed |
| NFR-PII-08 | Breach response: detect, log and notify Admin within 1 hour; supports notifying the authority and affected people within legal deadlines | Same |
| NFR-PII-09 | PII masked in lists, exports and logs (for example 98XXXXXX45) | Same |

### 5.3 KYC documents and encryption

These rules cover client and external auditor documents.

| ID | Requirement | Change |
|---|---|---|
| NFR-KYC-01 | KYC files stored encrypted at rest (AES-256) in object storage, never on the web server disk | Same |
| NFR-KYC-02 | Sensitive fields (ID numbers, bank account numbers) encrypted at field level in the database | Same |
| NFR-KYC-03 | Encryption keys held in a cloud key management service, rotated every 12 months; per-region keys | Same |
| NFR-KYC-04 | Files served only through short-lived signed links (5 minutes); downloads watermarked with user and time | Same |
| NFR-KYC-05 | Every view and download of a KYC document recorded in the audit log with a reason | Same |
| NFR-KYC-06 | Virus scan on every upload; allowed types PDF, JPG, PNG; maximum 20 MB per file. Excel is accepted only for data import | Changed |

### 5.4 Backup, geo-replication and recovery

| ID | Requirement | Change |
|---|---|---|
| NFR-BAK-01 | Database replicated continuously to a second geographic region; object storage (files, evidence) replicated cross-region | Same |
| NFR-BAK-02 | Daily full backup and point-in-time recovery for 35 days; monthly backups kept for 12 months | Same |
| NFR-BAK-03 | Backups encrypted with keys separate from production | Same |
| NFR-BAK-04 | Recovery point objective (RPO) 15 minutes; recovery time objective (RTO) 4 hours | Same |
| NFR-BAK-05 | Replication respects each client's data region (an EU client's data replicates between EU regions) | Same |
| NFR-BAK-06 | Restore drill every quarter, with a signed report | Same |

### 5.5 Audit trail

- Every create, update, delete, approval, login, export and file view is logged with user, time, IP and before/after values
- Secret audit dates are redacted in the log; their history is visible only to roles allowed to see the date
- Logs are append-only, tamper-evident and kept for 7 years

### 5.6 Performance, availability and usability

| ID | Requirement | Change |
|---|---|---|
| NFR-PER-01 | List and form screens load within 2 seconds for 95% of requests at 200 concurrent users | Same |
| NFR-PER-03 | Availability 99.5% monthly, excluding announced maintenance | Same |
| NFR-USE-01 | Screens follow the ElectEmb design system; usable at 360 px width; WCAG 2.1 AA contrast | Same |

---

## 6. Integrations, reports and delivery

### 6.1 Integrations

| System | Purpose | Version 1 |
|---|---|---|
| Email (SMTP) | Quotes, invoices, offers, reports, reminders | Yes |
| WhatsApp Business API | Quote links, offers, date confirmations, finding reminders | Yes |
| Maps / geocoding | Facility pin, check-in distance, auditor distance | Yes |
| E-signature | Client agreement and external auditor terms | Yes |
| GST e-invoice (IRN) | Tax invoice registration when turnover requires it | Yes |
| Sedex, Worldly and other portals | Audit status, reference and report | Manual entry; API later if available |
| Payment gateway | Online payment of proforma | Later |
| Tally / accounting | Export of invoices, receipts and payables | Later |

### 6.2 Reports and dashboards

- Pipeline: leads, enrollments, research, quotes, awaiting payment, scheduled, in progress, under review, released
- Allocation: unassigned audits, offers awaiting reply, decline reasons
- Auditor utilisation: audits and man-days per auditor per month, internal versus external, leave, travel days
- Scheduling: audits by scheme and type (announced / semi / unannounced), reschedules and reasons
- Quality: reviewer return rate per auditor, average days from audit to release
- Findings: open and overdue by scheme and severity, on-time closure %
- Finance: billed, collected, outstanding and ageing by client; auditor payables; margin per audit
- Compliance: consent status, pending data requests, KYC documents and auditor qualifications expiring

Reports hide secret dates from roles without access.

### 6.3 Acceptance criteria (sample)

Numbers 1 to 9 match v1.0. Number 10 is withdrawn.

1. An audit cannot move to Scheduled while the advance is unpaid, unless a credit exception is recorded.
2. For an unannounced audit, no email, WhatsApp or client link shows the date to the client or Sales before check-in.
3. A semi-announced audit sends the client only the window, and client links never show the exact day.
4. An auditor with a declared conflict for the client does not appear in the eligible list.
5. Check-in more than 500 m from the facility pin is flagged on the audit and in the review.
6. A Reviewer cannot approve an audit they conducted.
7. A KYC file opened by any user appears in the audit log with user, time and reason.
8. Withdrawing consent stops new processing for that purpose and is visible to Admin within 1 minute.
9. A restore from the secondary region completes within the 4-hour RTO in the quarterly drill.
10. *Withdrawn (questionnaire versions).*
11. An auditor whose qualification for the scheme expires before the audit date does not appear in the eligible list.
12. An external auditor with incomplete onboarding cannot be sent an offer.
13. An auditor who declines an unannounced audit never sees its exact date.
14. An external auditor cannot see client pricing, research findings or another auditor's audits.
15. A Reviewer reading the audit log cannot see the date of an unannounced audit.
16. A second factory with the same GSTIN can be added under the existing company.

### 6.4 Release phases

0. **Phase 0, Foundations:** sign-in and roles, audit log, file handling, encryption, notifications core.
1. **Phase 1, CRM and commercial:** leads, enrollment, KYC and consent, client research, quotation and agreement, proforma, payment, invoice.
2. **Phase 2, Auditors and allocation:** auditor pool, external onboarding, availability, eligibility, offers, scheduling, visit confirmation.
3. **Phase 3, Tracking and closure:** schemes and portal tracking, internal review, release, findings, payables, dashboards.
4. **Phase 4, Compliance hardening:** data subject requests, retention automation, per-client data regions, penetration test and restore drill sign-off.

### 6.5 Open issues

IDs match the [architecture document](ARCHITECTURE.md#13-decisions). D1, D2, D4 and D7 were confirmed on 2026-12-26: launch portals are Sedex and Worldly (Higg FEM), the CRM is independent of Electemb CRM, external auditors sign in themselves, and their payments are only recorded.

| ID | Question | Assumed for now |
|---|---|---|
| D3 | Will the consultancy also advise the factories it audits? | Not in phase 1; customer to decide. If yes, independence rules are needed before phase 2 allocation is final |
| D5 | Is GPS check-in needed, or is manual confirmation enough? | GPS, with manual fallback |
| D6 | Is internal review needed before portal submission? | Set per scheme |
| D8 | Will EU clients be enrolled before phase 4? | No |
| D9 | Cloud provider | Azure |

Business inputs still needed: rate cards, external auditor fee rules, tax deduction on auditor fees, rotation period, retention periods (confirmed with legal counsel for India and the EU), and each scheme's qualification and report-sharing rules.

---

## Appendix A: Requirements removed from v1.0

| ID | Original requirement | Reason |
|---|---|---|
| FR-VIS-03 | Log of meetings, tour, document review and interviews | Recorded on the portal |
| FR-VIS-04 | Attendees with signature on device | Recorded on the portal |
| FR-VIS-06 | Offline visit capture and sync | No fieldwork in the CRM; manual fallback in FR-VIS-07 |
| FR-QB-01 to 07 | Questionnaire builder | Questionnaire is on the portal |
| FR-AUD-01 to 06 | Audit execution, evidence, offline mode, scoring | Performed on the portal |
| FR-NC-02 | Auto-raised non-conformities | No questionnaire in the CRM |
| FR-NC-03 | NC list signed on device at the closing meeting | Handled on the portal or on paper |
| FR-CAP-01, 02 | Factory portal for corrective actions and proof | Submitted on the portal |
| FR-CAP-04 | Auditor verification of corrective actions | Done on the portal; the CRM tracks status |
| FR-REV-04 | Report PDF and evidence pack | Report comes from the portal |
| NFR-PER-02 | Offline opening of audits and photo sync | No offline app |
| NFR-PER-04 | Photo compression on device | No photo evidence in the CRM |
| §5.5 (part) | Hash per audit response | No responses stored |
| AC 10 | Audit keeps its questionnaire version | No questionnaire in the CRM |
