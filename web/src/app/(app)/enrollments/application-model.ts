import { EMAIL, GSTIN, KYC_FILE_TYPES, KYC_MAX_BYTES, MESSAGES, PAN, PHONE } from "@/lib/checks";
import type { CompanyListItem, ConsentPurpose, EnrollmentSource, EnrollmentStatus } from "@/lib/client-types";
import { checkFacility, facilityBody, type FacilityFields } from "../facilities/facility-model";

// The enrollment application while it is being filled in: its values, the checks each step
// makes, and how it becomes the API request. The client's own form uses the same rows and checks.

export const STATUS_LABELS: Record<EnrollmentStatus, string> = {
  Draft: "Draft",
  Submitted: "Submitted",
  UnderResearch: "Under research",
  OnHold: "On hold",
  Approved: "Approved",
  Rejected: "Rejected",
};

export const SOURCE_LABELS: Record<EnrollmentSource, string> = { Lead: "Lead", ExistingClient: "Existing client", ClientLink: "Client link" };

export const CONSENT_LABELS: Record<ConsentPurpose, string> = {
  AuditServices: "Audit services",
  ShareReportWithBrand: "Share report with brand",
  Marketing: "Marketing",
};

export const ENVIRONMENTAL_PERMIT = "Environmental permit";
export const FIXED_ROLES = ["Facility head", "EHS manager", "Billing contact"];

export type ContactRow = { fullName: string; role: string; phone: string; email: string; fixed?: boolean };
export type DocumentRow = { type: string; number: string; expiresOn: string; file: File | null; fixed?: boolean };

export type ApplicationValues = FacilityFields & {
  leadId: string;
  kind: "old" | "new";
  companyId: string;
  facilityId: string;
  facilityIsNew: boolean;
  legalName: string;
  tradeName: string;
  country: string;
  state: string;
  taxId: string;
  euTransferAllowed: boolean;
  consentGivenBy: string;
  consentChannel: string;
  consentAudit: boolean;
  consentShare: boolean;
  consentMarketing: boolean;
  contacts: ContactRow[];
  payer: "self" | "brand";
  brandId: string;
  documents: DocumentRow[];
  schemeCode: string;
  preferredFrom: string;
  preferredTo: string;
  lastAuditOn: string;
  scopeNotes: string;
};

export const entersFacility = (values: Pick<ApplicationValues, "kind" | "facilityIsNew">) => values.kind === "new" || values.facilityIsNew;

const filled = (row: ContactRow) => [row.fullName, row.phone, row.email].some((text) => text.trim() !== "");
const started = (row: DocumentRow) => Boolean(row.file) || row.number.trim() !== "" || row.expiresOn !== "";

/** Checks every contact row that must be complete. Rows left blank are ignored unless <c>required</c> says otherwise. */
export function checkContacts(rows: ContactRow[], required: (row: ContactRow) => boolean, errors: Record<string, string>) {
  rows.forEach((row, index) => {
    if (!required(row) && !filled(row)) return;
    const at = (field: keyof ContactRow) => `contacts.${index}.${field}`;
    if (!row.fullName.trim()) errors[at("fullName")] = "Enter the name.";
    if (!row.role) errors[at("role")] = "Choose a role.";
    if (!PHONE.test(row.phone.trim())) errors[at("phone")] = MESSAGES.phone;
    if (!EMAIL.test(row.email.trim())) errors[at("email")] = MESSAGES.email;
  });
}

/** Checks every document row that has been started. A row with nothing in it is not saved. */
export function checkDocuments(rows: DocumentRow[], errors: Record<string, string>) {
  rows.forEach((row, index) => {
    if (!started(row)) return;
    const at = (field: keyof DocumentRow) => `documents.${index}.${field}`;
    const number = row.number.trim().toUpperCase();
    if (!row.type) errors[at("type")] = "Choose a document type.";
    if (!number) errors[at("number")] = "Enter the document number.";
    else if (row.type === "PAN" && !PAN.test(number)) errors[at("number")] = MESSAGES.pan;
    if (row.type === ENVIRONMENTAL_PERMIT && !row.expiresOn) errors[at("expiresOn")] = "A permit needs an expiry date.";
    if (!row.file) errors[at("file")] = "Attach the scanned document.";
    else if (row.file.size === 0 || row.file.size > KYC_MAX_BYTES) errors[at("file")] = "The file must be 10 MB or smaller, and not empty.";
    else if (!KYC_FILE_TYPES.some((type) => row.file!.name.toLowerCase().endsWith(type))) errors[at("file")] = "Upload a PDF, JPG or PNG file.";
  });
}

export const STEPS = ["Client and facility", "Contacts and consent", "KYC documents", "Scheme and review"];

export type CheckContext = { companies: CompanyListItem[]; euCountries: string[]; today: string };

/** The mistakes on one step of the staff application, by field. */
export function checkStep(step: number, values: ApplicationValues, context: CheckContext): Record<string, string> {
  const errors: Record<string, string> = {};
  if (step === 0) {
    if (values.kind === "old") {
      if (!values.companyId) errors.companyId = "Choose a company.";
      else if (!values.facilityIsNew && !values.facilityId) errors.facilityId = "Choose a facility.";
    } else {
      const taxId = values.taxId.trim().toUpperCase();
      if (!values.legalName.trim()) errors.legalName = "Enter the legal name.";
      if (!values.tradeName.trim()) errors.tradeName = "Enter the trade name.";
      if (!values.country) errors.country = "Choose a country.";
      if (values.country === "India" && !values.state) errors.state = "Choose a state.";
      if (!taxId) errors.taxId = "Enter the GSTIN or tax ID.";
      else if (values.country === "India" && !GSTIN.test(taxId)) errors.taxId = MESSAGES.gstin;
      else if (context.companies.some((company) => company.taxId === taxId)) errors.taxId = "This GSTIN is already on record. Add the facility to that company.";
      if (context.euCountries.includes(values.country) && !values.euTransferAllowed) {
        errors.euTransferAllowed = "This client cannot be enrolled without transfer permission.";
      }
    }
    if (entersFacility(values) && !(values.kind === "old" && !values.companyId)) Object.assign(errors, checkFacility(values, true));
  }
  if (step === 1) {
    if (!values.consentGivenBy.trim()) errors.consentGivenBy = "Enter who gave consent.";
    if (!values.consentChannel) errors.consentChannel = "Choose how it was given.";
    if (!values.consentAudit) errors.consentAudit = "This consent is needed to continue.";
    // A new client has nobody on record yet, so its three named contacts are all needed.
    checkContacts(values.contacts, (row) => values.kind === "new" && Boolean(row.fixed), errors);
    if (values.payer === "brand" && !values.brandId) errors.brandId = "Choose the paying brand.";
  }
  if (step === 2) checkDocuments(values.documents, errors);
  if (step === 3) {
    if (!values.schemeCode) errors.schemeCode = "Choose a scheme.";
    if (values.preferredFrom && values.preferredTo && values.preferredTo < values.preferredFrom) {
      errors.preferredTo = "The end of the preferred period is before its start.";
    }
    if (values.lastAuditOn && values.lastAuditOn > context.today) errors.lastAuditOn = "The last audit cannot be in the future.";
  }
  return errors;
}

/**
 * The document rows as the API expects them, and the files to send beside them, by key.
 * Every row is sent, so the row numbers in the API's answer are the form's row numbers;
 * the API saves only the rows that name a file.
 */
export function documentParts(rows: DocumentRow[]) {
  const files: [key: string, file: File][] = [];
  const documents = rows.map((row, index) => {
    const fileKey = row.file ? `doc${index}` : null;
    if (row.file && fileKey) files.push([fileKey, row.file]);
    return { type: row.type || null, number: row.number.trim() || null, expiresOn: row.expiresOn || null, fileKey };
  });
  return { documents, files };
}

/** The whole application as multipart form data: the details as JSON, and one part per attached file. */
export function applicationFormData(values: ApplicationValues): FormData {
  const isNew = values.kind === "new";
  const { documents, files } = documentParts(values.documents);
  const payload = {
    leadId: values.leadId || null,
    companyId: isNew ? null : values.companyId,
    company: isNew
      ? {
          legalName: values.legalName,
          tradeName: values.tradeName,
          relationship: "Factory",
          country: values.country,
          state: values.country === "India" ? values.state : null,
          city: values.city,
          taxId: values.taxId.trim().toUpperCase(),
          website: null,
          ownerId: null,
          status: "Active",
          dataRegion: "India",
          euTransferAllowed: values.euTransferAllowed,
        }
      : null,
    facilityId: entersFacility(values) ? null : values.facilityId,
    facility: entersFacility(values) ? facilityBody(values, "00000000-0000-0000-0000-000000000000") : null,
    consent: {
      givenBy: values.consentGivenBy,
      channel: values.consentChannel,
      auditServices: values.consentAudit,
      shareReportWithBrand: values.consentShare,
      marketing: values.consentMarketing,
    },
    contacts: values.contacts.filter(filled).map((row) => ({ fullName: row.fullName, role: row.role, phone: row.phone, email: row.email, consent: true })),
    payingCompanyId: values.payer === "brand" ? values.brandId : null,
    documents,
    schemeCode: values.schemeCode,
    preferredFrom: values.preferredFrom || null,
    preferredTo: values.preferredTo || null,
    lastAuditOn: values.lastAuditOn || null,
    scopeNotes: values.scopeNotes.trim() || null,
  };
  const data = new FormData();
  data.set("payload", JSON.stringify(payload));
  for (const [key, file] of files) data.set(key, file);
  return data;
}

const COMPANY_FIELDS: Record<string, string> = { City: "city", EuTransferAllowed: "euTransferAllowed" };
const CONSENT_FIELDS: Record<string, string> = { GivenBy: "consentGivenBy", Channel: "consentChannel", AuditServices: "consentAudit" };
const lowerFirst = (text: string) => text.charAt(0).toLowerCase() + text.slice(1);

/** Turns the field names in the API's answer into this form's field names, so each message lands on its box. */
export function applicationErrors(errors: Record<string, string[]>): Record<string, string[]> {
  const mapped: Record<string, string[]> = {};
  for (const [name, messages] of Object.entries(errors)) {
    const [head, ...rest] = name.split(".");
    const tail = rest.join(".");
    const row = /^(Contacts|Documents)\[(\d+)\]$/.exec(head);
    let key: string;
    if (row) key = `${lowerFirst(row[1])}.${row[2]}.${lowerFirst(tail)}`;
    else if (head === "Company") key = COMPANY_FIELDS[tail] ?? lowerFirst(tail);
    else if (head === "Consent") key = CONSENT_FIELDS[tail] ?? "consentAudit";
    else if (head === "Facility") key = tail.startsWith("portalIds.") ? tail : lowerFirst(tail);
    else if (head === "PayingCompanyId") key = "brandId";
    else key = lowerFirst(name);
    mapped[key] = [...(mapped[key] ?? []), ...messages];
  }
  return mapped;
}

/** The step a field is on, so a message from the server can be shown where it belongs. */
export function stepOf(field: string): number {
  if (/^(consent|contacts|brandId|payer)/.test(field)) return 1;
  if (field.startsWith("documents")) return 2;
  if (/^(schemeCode|preferred|lastAuditOn|scopeNotes)/.test(field)) return 3;
  return 0;
}
