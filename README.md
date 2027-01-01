# Audit CRM (Blue Planet Assurance)

A CRM for an audit consultancy: clients from lead to payment, allocation of internal and external auditors, and tracking of each audit to closure. The audit itself is performed on the scheme portal (Sedex, Worldly).

- [Requirements (SRS v2.0)](docs/SRS.md)
- [Architecture](docs/ARCHITECTURE.md)
- [Entity plan](docs/ENTITIES.md)

## What is built

- **Identity**: sign-in, two-factor authentication, sessions, roles and permissions.
- **Clients**: leads (list, board, activity log, follow-ups), companies (contacts, KYC documents) and facilities (location pin, portal IDs, dates to avoid).
- **Enrollment**: one application that saves the client, facility, contacts, consent, KYC documents and the audit request together; the list with hold, resume, edit and delete; conversion of a lead; and a one-use link at `/client/enrollment/{token}` that lets a client fill in the form without an account. There is no email sender yet, so staff copy the link and send it themselves.
- **Client research**: six checks on each submitted enrollment, a risk rating from the most serious finding, and a Go, Go with conditions or No-go decision that approves or closes the enrollment. A high finding needs a Reviewer, who can approve, change or return it. Operations records, Admin and Reviewer read, Sales sees the result only.
- **Quotations and agreements**: a quotation for each approved enrollment, priced from the scheme's rate card (man-days by worker count, travel, lodging, report and portal fees), with GST worked out from the client's state or US dollars without tax for a client abroad. Revisions keep their history. A discount above the limit needs an Admin before the quotation can be sent or accepted. Accepting creates the offer agreement, which the client signs through a private link at `/client/agreement/{token}` or which staff close by uploading the signed copy. Nothing is emailed yet: "Send" records that the quotation went out, and staff copy the signing link themselves. Signing raises the proforma invoice. It does not yet create the audit, which comes with scheduling.
- **Proforma invoices and payments**: signing an agreement raises the proforma for the advance agreed (`PI-<financial year>-NNN`, due in 7 days). Finance can change the advance until the first payment, records payments in part or in full with mode, UTR, bank account and an optional bank advice, and each payment gets a receipt (`RC-<financial year>-NNN`) that prints. The audit may be scheduled once the advance is in, or once Finance approves a credit exception. Admin, Sales and Operations read; only Finance records. There is no payment reminder or payment gateway yet, and nothing is emailed.
- **Tax invoices, credit notes and outstanding**: Finance raises the GST tax invoice from a proforma once the advance is in or a credit exception is approved (`INV-<financial year>-NNN`, due in 15 days, one per proforma). It carries CGST and SGST, IGST, or export under LUT as the quotation worked out, shows what has been received and the balance, and prints. Every receipt on the proforma counts against the invoice, and a payment can be recorded from the invoice. An invoice is never edited or deleted: a credit note (`CN-<financial year>-NNN`) takes an amount off it, with a reason. A rupee invoice shows as pending for e-invoice (IRN) until Finance marks it registered; there is no link to the e-invoice portal. Outstanding lists what each client still owes by days past due, per currency. Refunds are not built: when credit notes and receipts exceed the invoice, the invoice shows the amount owed back.
- **Auditor pool and audit firms**: employees, freelancers and firm auditors in one list, each with base city, languages, regions and a qualification per scheme (registration number, validity and proof). A qualification shows as expiring in its last 45 days and as expired after that. An external auditor also has a fee, PAN, ID document and bank details, and stays in onboarding, with no offers, until KYC is verified, the terms and confidentiality agreement are signed and bank details are on file. Leave, declared availability and conflicts of interest are kept for allocation to use. PAN, account number, phone and email are masked and shown in full only with a reason. Operations add and edit; Admin edits; Finance reads fees and bank details; Reviewer reads. Not built yet: the auditor's own sign-in, Excel import, and audit counts and performance, which need the audits module.
- **Rate cards and business details**: Admin keeps the rate cards (Rate cards), the name, address, GSTIN, GST rate, default advance and discount limit printed on documents, and the bank accounts printed on proformas (Organisation settings). Fill in the business details and add a bank account before the first quotation goes out.
- **Shared services**: the audit log, file storage and field encryption that the modules use.

| Folder | Contents |
|---|---|
| `src/Crm.Api` | The API host (.NET 10, Minimal APIs) |
| `src/BuildingBlocks` | `Crm.SharedKernel` (results, security, audit and file contracts), `Crm.Web.Common` (permission-based authorization) and `Crm.Infrastructure.Common` (audit log, file storage, field encryption) |
| `src/Modules/Identity` | The identity module: Domain, Application, Infrastructure, Contracts, Endpoints |
| `src/Modules/Clients` | Leads, companies, contacts, KYC documents, facilities, enrollments, consent records, client links, client research, rate cards, quotations, agreements, proformas, payments, bank accounts, tax invoices and credit notes, in the same five layers |
| `src/Modules/Auditors` | The auditor pool: audit firms, auditors, qualifications, conflicts, leave and availability (schema `auditors`) |
| `src/Modules/Portals` | The scheme catalogue (Sedex SMETA, Higg FEM, SLCP). Scheme administration and portal tracking come later |
| `tests` | Unit, architecture and integration tests |
| `web` | The Next.js web application (App Router, server-side rendering) |

## Run it locally

You need the .NET 10 SDK, Node.js 20 or later, and PostgreSQL 15 or later installed (`initdb` and `pg_ctl` on your PATH).

```bash
# 1. A PostgreSQL server for this project only, on port 5440 (data in .localdb/, no password)
scripts/dev-db.sh start

# 2. The API on http://localhost:5080. It creates the tables and the first administrator.
dotnet run --project src/Crm.Api

# 3. The web application on http://localhost:3000
cd web && npm install && npm run dev
```

**First sign-in.** With an empty database the API creates the administrator `admin@blueplanet.example` with the password `BluePlanet-Admin-2027`. Sign in at http://localhost:3000 and set up an authenticator app when asked. Both values are under `Identity:BootstrapAdmin` in `src/Crm.Api/appsettings.Development.json`.

The seed password works in Development only: the API refuses to start if `Identity:BootstrapAdmin:Password` is set in any other environment, and it never replaces a password the administrator has already chosen. Without it, the administrator gets an invitation link instead (in Development, look for `DEV ONLY invitation link` in the API log).

No email is sent yet. Invitation and password-reset links appear in the API log in Development.

## Tests

```bash
scripts/dev-db.sh start      # integration tests use the database bp_audit_crm_test
dotnet test BpAuditCrm.slnx
```

Set `CRM_TEST_DB` to a connection string to use another server. The test database is dropped and recreated on every run.

## Database changes

```bash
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
| `identity` | `CrmIdentityDbContext` | `src/Modules/Identity/Crm.Identity.Infrastructure` |
| `crm` | `ClientsDbContext` | `src/Modules/Clients/Crm.Clients.Infrastructure` |
| `portals` | `PortalsDbContext` | `src/Modules/Portals/Crm.Portals.Infrastructure` |
| `shared` | `SharedDbContext` | `src/BuildingBlocks/Crm.Infrastructure.Common` |

The permissions a role starts with are applied only when the role is first created. To give an existing role a new permission, add a migration that inserts it (see `ClientModulePermissions`).

Migrations are applied at start-up only when `Database:MigrateOnStartup` is `true` (the Development default). In other environments apply them as a deployment step.

## Settings that must be supplied outside Development

| Setting | Where | Purpose |
|---|---|---|
| `ConnectionStrings__Crm` | API | PostgreSQL connection string |
| `Identity__Jwt__SigningKey` | API | Signs access tokens. At least 32 random bytes, from a secret store |
| `Identity__WebBaseUrl` | API | Base address used in invitation and reset links |
| `ForwardedHeaders__KnownProxies__0` | API | Address of the web server, so the API trusts the client address it forwards |
| `API_BASE_URL` | Web | Address of the API, reachable from the web server |
| `SESSION_SECRET` | Web | Encrypts session cookies. At least 32 random characters |

The number of days a device is remembered, the idle timeout and the session lifetime are not deployment settings. An administrator changes them in the application under **Administration → Organisation settings**.
