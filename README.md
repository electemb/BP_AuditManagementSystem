# Audit CRM (Blue Planet Assurance)

A CRM for an audit consultancy: clients from lead to payment, allocation of internal and external auditors, and tracking of each audit to closure. The audit itself is performed on the scheme portal (Sedex, Worldly).

- [Requirements (SRS v2.0)](docs/SRS.md)
- [Architecture](docs/ARCHITECTURE.md)
- [Entity plan](docs/ENTITIES.md)
- [Screen prototype](docs/html/Blue_Planet_Audit_CRM.html): where it differs from the SRS, the prototype is followed. It has no delete anywhere, so records are closed, cancelled or ended instead.

## What is built

- **Identity**: sign-in, two-factor authentication, sessions, roles and permissions.
- **Clients**: leads (list, board, activity log, follow-ups), companies (contacts, KYC documents) and facilities (location pin, portal IDs, dates to avoid).
- **Enrollment**: one application that saves the client, facility, contacts, consent, KYC documents and the audit request together; the list with hold and resume; conversion of a lead; and a one-use link at `/client/enrollment/{token}` that lets a client fill in the form without an account. There is no email sender yet, so staff copy the link and send it themselves.
- **Client research**: six checks on each submitted enrollment, a risk rating from the most serious finding, and a Go, Go with conditions or No-go decision that approves or closes the enrollment. A high finding needs a Reviewer, who can approve, change or return it. Operations records, Admin and Reviewer read, Sales sees the result only.
- **Quotations and agreements**: a quotation for each approved enrollment, priced from the scheme's rate card (man-days by worker count, travel, lodging, report and portal fees), with GST worked out from the client's state or US dollars without tax for a client abroad. Revisions keep their history. A discount above the limit needs an Admin before the quotation can be sent or accepted. Accepting creates the offer agreement, which the client signs through a private link at `/client/agreement/{token}` or which staff close by uploading the signed copy. Nothing is emailed yet: "Send" records that the quotation went out, and staff copy the signing link themselves. Signing raises the proforma invoice. It does not yet create the audit, which comes with scheduling.
- **Proforma invoices and payments**: signing an agreement raises the proforma for the advance agreed (`PI-<financial year>-NNN`, due in 7 days). Finance can change the advance until the first payment, records payments in part or in full with mode, UTR, bank account and an optional bank advice, and each payment gets a receipt (`RC-<financial year>-NNN`) that prints. The audit may be scheduled once the advance is in, or once Finance approves a credit exception. Admin, Sales and Operations read; only Finance records. There is no payment reminder or payment gateway yet, and nothing is emailed.
- **Tax invoices, credit notes and outstanding**: Finance raises the GST tax invoice from a proforma once the advance is in or a credit exception is approved (`INV-<financial year>-NNN`, due in 15 days, one per proforma). It carries CGST and SGST, IGST, or export under LUT as the quotation worked out, shows what has been received and the balance, and prints. Every receipt on the proforma counts against the invoice, and a payment can be recorded from the invoice. An invoice is never edited or deleted: a credit note (`CN-<financial year>-NNN`) takes an amount off it, with a reason. A rupee invoice shows as pending for e-invoice (IRN) until Finance marks it registered; there is no link to the e-invoice portal. Outstanding lists what each client still owes by days past due, per currency. Refunds are not built: when credit notes and receipts exceed the invoice, the invoice shows the amount owed back.
- **Auditor pool and audit firms**: full-time, freelance and contract auditors in one list, each with base city, languages, regions and a qualification per scheme (registration number, validity and proof). A qualification shows as expiring in its last 45 days and as expired after that. A freelance or contract auditor also has a fee, PAN, ID document and bank details, and stays in onboarding, with no offers, until KYC is verified, the terms and confidentiality agreement are signed and bank details are on file. Leave, declared availability and conflicts of interest are kept for allocation to use. PAN, account number, phone and email are masked and shown in full only with a reason. Operations add and edit; Admin edits; Finance reads fees and bank details; Reviewer reads. Each auditor has a CV (education, which is required, training, certifications and work experience, each with an optional certificate) and an audit history, to which audits done before joining can be added with proof. Adding an auditor creates their login with the Internal or External Auditor role; an Admin sends the invitation from Users, and ending the engagement stops the sign-in. Not built yet: Excel import, and performance figures, which need the audits module.
- **Code of conduct**: one versioned text that every auditor accepts after signing in, by typing their name. Nobody is offered work until they have accepted the version in force. The office sees who has accepted; an Admin publishes a new version, after which everyone accepts again. "Remind pending" is written to the audit log only, since nothing is sent yet.
- **Allocation and offers**: an audit (`AUD-<year>-NNNN`) arrives in Allocation once the advance on its proforma is received or a credit exception is approved. Operations set how the client is told (announced, semi-announced or unannounced), the date range and the first day on site; the first day of a semi-announced or unannounced audit is kept in a separate table and is sealed for everyone without the matching permission. The system then checks every auditor against six rules (qualified for the scheme on every audit day, available, no conflict with the client or the party paying, rotation period met, code of conduct accepted, onboarding complete) and ranks those who pass by distance, language and cost. Operations send an offer (`OF-NNNN`) to one auditor at a time, or assign an auditor who has already agreed. The auditor answers after signing in; the checks run again at each step, and an accepted offer schedules the audit. An offer shows only the date range of a semi-announced or unannounced audit, and expires after the time chosen. The rotation period and the usual offer expiry are set under Organisation settings. Admin reads; Operations do the work. Not built yet: the client's own sign-in (so the client's confirmation of an announced date is a tick box), and notifications.
- **All audits, audit page and calendar**: every audit from cleared payment onwards in one list, each with a page showing its stage, the facility and site contact, the linked enrollment, quotation, proforma and invoice, the offers, the visit and the history. Operations can move a booked audit, give it to another auditor or cancel it, until the auditor arrives. Moving and cancelling record who asked, the reason and any charge. When an audit is moved, the checks run again for its auditor on the new dates; if they no longer pass, the auditor is removed and the audit returns to Allocation. The calendar shows audit days and leave by month or by auditor. A date sealed for the reader's role is not placed on it: the audit is listed below instead, and the auditor shows as busy only for the date range of a semi-announced audit. A reason that could name a sealed date is hidden with it. Admin, Sales, Operations and the Reviewer can open these pages; each sees the parts their role allows. Not built yet: billing the charge (it is recorded for Finance to read), and the plan and documents parts of the audit page.
- **Visits and expenses**: the auditor checks in from a phone on the day of the audit or later. The phone's location is measured against the facility pin; a check-in further away than the distance set under Organisation settings (500 m at first) is kept and flagged, never refused. Checking in puts the audit In progress and opens a secret date to everyone who can see the audit; checking out ends fieldwork. When there is no signal, Operations confirm the visit with the arrival date, time and a reason, and the audit date becomes the arrival date; Operations can also confirm the end of fieldwork with a reason. After arriving, the auditor claims travel, food and lodging (`EX-NNNN`), each with a receipt; Operations approve one or many, or reject with a reason the auditor sees. The office page *Visits and expenses* shows visits to Admin, Operations and the Reviewer, and expenses to Admin, Operations and Finance. Each audit has a visit page with the location check, attendance and claims. Not built yet: the selfie at check-in, and notifications.
- **Internal review**: a second person checks each audit before it is submitted on the portal. After fieldwork the auditor or Operations save the portal reference and link (never a portal password) and send the audit to a Reviewer, with a note and a draft report if they wish. Any Reviewer can decide, except the one who carried out the audit. Approving needs all five quality checks ticked; returning needs a reason, which the auditor sees and answers by correcting the record and sending it again. The page *Internal review* lists every review for Admin, Operations and the Reviewer, and each audit page has an Internal review tab. Sales see in the history that an audit is under review or returned, but not what the Reviewer wrote or the portal reference. Whether a scheme needs a review is set per scheme (SMETA and Higg do, SLCP does not) under Schemes and portals. Not built yet: notifications.
- **Portal tracking**: where each audit stands on Sedex or Worldly, entered by hand. The auditor or Operations save the reference, move the stage forward and, once the review is approved (or the scheme needs none), record the submission. Operations then release the report: for SMETA by a secure link to a stored copy, or for any scheme by telling the client it is on the portal. The client opens `/client/report/{token}` without an account; the link works for 14 days, is shown once, and making a new one ends the old one. The page *Portal tracking* lists every audit after fieldwork and marks as late those without an update for 5 days (SMETA) or 7 days (Higg, SLCP). Sales see an audit's portal record only after release; Finance do not see it. Not built yet: emailing the client or the auditor (a reminder is only written to the audit log), and reminders on a timer.
- **Auditor's own pages**: an auditor who signs in gets a lighter frame that works on a phone, with five tabs.
  - *Offers*: each waiting offer as a card (facility, scheme, man-days, date or date range, fee, distance, reply-by). Accepting asks about a conflict of interest: "no conflict" books the audit, "I have a conflict" declines it and puts the conflict on the auditor's record. Declining needs a reason. If the checks no longer pass when the auditor accepts, the offer is withdrawn and goes back to Operations.
  - *Booked*: accepted audits with the exact day (also for a secret date, which the auditor must know), venue and directions. Every audit after fieldwork is listed under *Needs your update* with its status. *My dates* holds available days, days off and booked audits.
  - *Check in*: the audit the auditor is at, with Check out; audits due today, with Check in; and earlier visits. The same buttons are on each booked audit and on the audit's own page.
  - *Expenses*: what waits for approval and what is approved, the auditor's claims with their receipts, and the form to add one.
  - *My profile*: contact details, conflicts of interest, employment, fee and masked bank account, qualifications, CV, audit history and the code of conduct. An auditor edits their contact details, declares conflicts, adds qualifications, and keeps their CV and earlier audits. Fee, onboarding and bank details stay with the office.
  - *My payments*: what each audit pays, in fee, approved expenses and tax deducted, and whether it is waiting, approved or paid. A full-time auditor sees expenses only.
  - Not built yet: confirming project details and reference documents.
- **Findings and closing**: what the audit found, followed until the portal shows it as closed. The auditor or Operations add each finding once the report is released (`FD-NNNN`: portal reference, title, severity, due date) and copy its status from the portal: Open, Submitted or Closed, and a closed one can be opened again. Overdue is worked out from the due date. Operations can close several at once, and close the audit when no finding is left open; a closed audit is final. The page *Findings* lists them for Admin and Operations, and the full text stays on the portal. Not built yet: reminders to the facility (they are written to the audit log only).
- **Auditor payables**: when fieldwork ends, the fee of the accepted offer and the auditor's approved expenses become one payable (`PY-NNNN`). Operations approve it, one or many at a time, once every claim is decided; that fixes the amount and ends new claims for the audit. Finance pays at the bank and records the tax deducted (10% of the fee is suggested), the date, mode and reference. A full-time auditor is paid no fee, and a payable with nothing owed is settled when approved. Finance and Admin also see the margin of each audit; it stays blank for a client billed in dollars, because no exchange rate is kept.
- **Schemes and portals**: Admin adds and changes the audit schemes: portal name and address, the qualification an auditor needs, the stages in order, the days after which an audit is late, whether it needs an internal review, whether a copy of the report may be stored, and the finding severities with their usual days to close. Audits already on a portal keep the stages they started with.
- **Reports**: sales, audits, auditors, finance and compliance, for the schemes and dates chosen, each shown only to roles that may read the records behind it. Compliance shows today's position and has no filters. Rupees and dollars are never added together. Left out because nothing records them yet: travel days and on-time submission.
- **Message templates**: the wording of 16 messages, with who gets each and through which channel. Admin edit the text and switch a message on or off. Each message may use only the fields in its list: a message that can reach a client whose date is secret has no date field, and a text that uses one is refused, in the subject too. Nothing is sent yet; this is the wording the sender will use.
- **Consent register**: every consent given with an enrollment, by person and purpose. Admin record a withdrawal, or send the person a private link, `/client/consent/{token}` (30 days), where they can see and withdraw their consents and ask about their data. Withdrawing consent for audit services stops a new quotation for that enrollment.
- **Data requests**: requests to see, correct or delete personal data (due in 30 days). Completing one needs the person's identity checked and an outcome in writing. Admin can download everything held about the person; each download is logged.
- **Retention**: how long seven kinds of record are kept. A nightly job removes or anonymises what is past its time. **The job is off until `Retention:Enabled` is set to `true`**: have the periods confirmed by counsel first, because what it removes cannot be brought back.
- **Audit log**: who did what, when and from where, with sign-ins, for Admin and the Reviewer. Entries cannot be edited, and each carries a fingerprint of the one before, so "Check the log" finds an entry that was changed or taken out. Sign-ins are shown from their own list and are not part of that check.
- **Rate cards and business details**: Admin keeps the rate cards (Rate cards), the application name and logo shown in the menu, on the sign-in page and on documents, the name, address, GSTIN, GST rate, default advance and discount limit printed on documents, and the bank accounts printed on proformas (Organisation settings). Fill in the business details and add a bank account before the first quotation goes out.
- **Shared services**: the audit log, file storage and field encryption that the modules use.

| Folder | Contents |
|---|---|
| `backend/src/Crm.Api` | The API host (.NET 10, Minimal APIs) |
| `backend/src/BuildingBlocks` | `Crm.SharedKernel` (results, security, audit and file contracts), `Crm.Web.Common` (permission-based authorization) and `Crm.Infrastructure.Common` (audit log, file storage, field encryption) |
| `backend/src/Modules/Identity` | The identity module: Domain, Application, Infrastructure, Contracts, Endpoints |
| `backend/src/Modules/Clients` | Leads, companies, contacts, KYC documents, facilities, enrollments, consent records, client links, client research, rate cards, quotations, agreements, proformas, payments, bank accounts, tax invoices, credit notes and data requests, in the same five layers |
| `backend/src/Modules/Auditors` | The auditor pool: audit firms, auditors, qualifications, conflicts, leave and availability (schema `auditors`) |
| `backend/src/Modules/Scheduling` | Allocation and visits: audits, their dates, eligibility, offers, visits, expenses, internal review, portal tracking, findings, payables and their settings (schema `scheduling`) |
| `backend/src/Modules/Portals` | The scheme catalogue (Sedex SMETA, Higg FEM, SLCP, and any an Admin adds) with its administration. Portal tracking is in the Scheduling module |
| `backend/src/Modules/Administration` | Message templates, retention rules with the nightly job, and the audit log screen (schema `administration`) |
| `backend/tests` | Unit, architecture and integration tests |
| `frontend` | The Next.js web application (App Router, server-side rendering) |

## Run it locally

You need the .NET 10 SDK, Node.js 20 or later, and PostgreSQL 15 or later installed (`initdb` and `pg_ctl` on your PATH).

```bash
# 1. A PostgreSQL server for this project only, on port 5440 (data in backend/.localdb/, no password)
backend/scripts/dev-db.sh start

# 2. The API on http://localhost:5080. It creates the tables and the first administrator.
dotnet run --project backend/src/Crm.Api

# 3. The web application on http://localhost:3000
cd frontend && npm install && npm run dev
```

**First sign-in.** With an empty database the API creates the administrator `admin@blueplanet.example` with the password `BluePlanet-Admin-2027`. Sign in at http://localhost:3000 and set up an authenticator app when asked. Both values are under `Identity:BootstrapAdmin` in `backend/src/Crm.Api/appsettings.Development.json`.

The seed password works in Development only: the API refuses to start if `Identity:BootstrapAdmin:Password` is set in any other environment, and it never replaces a password the administrator has already chosen. Without it, the administrator gets an invitation link instead (in Development, look for `DEV ONLY invitation link` in the API log).

No email is sent yet. Invitation and password-reset links appear in the API log in Development.

## Tests

```bash
backend/scripts/dev-db.sh start      # integration tests use the database bp_audit_crm_test
dotnet test backend/BpAuditCrm.slnx
```

Set `CRM_TEST_DB` to a connection string to use another server. The test database is dropped and recreated on every run.

## Database changes

```bash
cd backend
dotnet tool restore
dotnet ef migrations add <Name> \
  --context CrmIdentityDbContext \
  --project src/Modules/Identity/Crm.Identity.Infrastructure \
  --startup-project src/Crm.Api \
  --output-dir Persistence/Migrations
```

Each module owns one schema and one DbContext, so name the context and its project:

| Schema | Context | Project |
|---|---|---|
| `identity` | `CrmIdentityDbContext` | `backend/src/Modules/Identity/Crm.Identity.Infrastructure` |
| `crm` | `ClientsDbContext` | `backend/src/Modules/Clients/Crm.Clients.Infrastructure` |
| `portals` | `PortalsDbContext` | `backend/src/Modules/Portals/Crm.Portals.Infrastructure` |
| `auditors` | `AuditorsDbContext` | `backend/src/Modules/Auditors/Crm.Auditors.Infrastructure` |
| `scheduling` | `SchedulingDbContext` | `backend/src/Modules/Scheduling/Crm.Scheduling.Infrastructure` |
| `administration` | `AdministrationDbContext` | `backend/src/Modules/Administration/Crm.Administration.Infrastructure` |
| `shared` | `SharedDbContext` | `backend/src/BuildingBlocks/Crm.Infrastructure.Common` |

The permissions a role starts with are applied only when the role is first created. To give an existing role a new permission, add a migration that inserts it (see `ClientModulePermissions`).

Migrations are applied at start-up only when `Database:MigrateOnStartup` is `true` (the Development default). In other environments apply them as a deployment step.

## Settings that must be supplied outside Development

| Setting | Where | Purpose |
|---|---|---|
| `ConnectionStrings__Crm` | API | PostgreSQL connection string |
| `Identity__Jwt__SigningKey` | API | Signs access tokens. At least 32 random bytes, from a secret store |
| `Identity__WebBaseUrl` | API | Base address used in invitation and reset links |
| `ForwardedHeaders__KnownProxies__0` | API | Address of the web server, so the API trusts the client address it forwards |
| `Retention__Enabled` | API | `true` starts the nightly retention job. Off by default; see Retention above |
| `API_BASE_URL` | Web | Address of the API, reachable from the web server |
| `SESSION_SECRET` | Web | Encrypts session cookies. At least 32 random characters |

The number of days a device is remembered, the idle timeout and the session lifetime are not deployment settings. An administrator changes them in the application under **Administration → Organisation settings**.
