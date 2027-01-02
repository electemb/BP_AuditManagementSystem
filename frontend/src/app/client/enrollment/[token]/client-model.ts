import { applicationErrors, checkDocuments, documentParts, type DocumentRow } from "@/app/(app)/enrollments/application-model";
import { checkFacility, facilityBody, type FacilityFields } from "@/app/(app)/facilities/facility-model";
import { EMAIL, GSTIN, MESSAGES, PHONE } from "@/lib/checks";

// The client's own enrollment form: its values, the checks each step makes, and the request it sends.

export const CLIENT_STEPS = ["Consent and contact", "Your factory", "Documents", "Audit"];

export type ClientValues = FacilityFields & {
  consentAudit: boolean;
  consentShare: boolean;
  consentMarketing: boolean;
  fullName: string;
  jobTitle: string;
  phone: string;
  email: string;
  legalName: string;
  tradeName: string;
  country: string;
  state: string;
  taxId: string;
  documents: DocumentRow[];
  schemeCode: string;
  buyerName: string;
  reportNeededBy: string;
  notes: string;
};

export function checkClientStep(step: number, values: ClientValues, today: string): Record<string, string> {
  const errors: Record<string, string> = {};
  if (step === 0) {
    if (!values.consentAudit) errors.consentAudit = "We need this to continue.";
    if (!values.fullName.trim()) errors.fullName = "Enter your name.";
    if (!values.jobTitle.trim()) errors.jobTitle = "Enter your job title.";
    if (!PHONE.test(values.phone.trim()) || values.phone.includes("X")) errors.phone = MESSAGES.phone;
    if (!EMAIL.test(values.email.trim())) errors.email = MESSAGES.email;
  }
  if (step === 1) {
    const taxId = values.taxId.trim().toUpperCase();
    if (!values.legalName.trim()) errors.legalName = "Enter the legal name.";
    if (!values.country) errors.country = "Choose a country.";
    if (values.country === "India" && !values.state) errors.state = "Choose a state.";
    if (!taxId) errors.taxId = "Enter the GSTIN or tax ID.";
    else if (values.country === "India" && !GSTIN.test(taxId)) errors.taxId = MESSAGES.gstin;
    Object.assign(errors, checkFacility(values, true));
  }
  if (step === 2) checkDocuments(values.documents, errors);
  if (step === 3) {
    if (!values.schemeCode) errors.schemeCode = "Choose a scheme.";
    if (values.reportNeededBy && values.reportNeededBy < today) errors.reportNeededBy = "Choose today or a later date.";
  }
  return errors;
}

export function clientFormData(values: ClientValues): FormData {
  const { documents, files } = documentParts(values.documents);
  const payload = {
    consentAuditServices: values.consentAudit,
    consentShareReport: values.consentShare,
    consentMarketing: values.consentMarketing,
    fullName: values.fullName,
    jobTitle: values.jobTitle,
    phone: values.phone,
    email: values.email,
    legalName: values.legalName,
    tradeName: values.tradeName.trim() || null,
    country: values.country,
    state: values.country === "India" ? values.state : null,
    taxId: values.taxId.trim().toUpperCase(),
    facility: facilityBody(values, "00000000-0000-0000-0000-000000000000"),
    documents,
    schemeCode: values.schemeCode,
    buyerName: values.buyerName.trim() || null,
    reportNeededBy: values.reportNeededBy || null,
    notes: values.notes.trim() || null,
  };
  const data = new FormData();
  data.set("payload", JSON.stringify(payload));
  for (const [key, file] of files) data.set(key, file);
  return data;
}

// The API checks the client's form as an application with one contact, so its answer names that contact's fields.
const OWN_NAMES: Record<string, string> = {
  "contacts.0.fullName": "fullName",
  "contacts.0.role": "jobTitle",
  "contacts.0.phone": "phone",
  "contacts.0.email": "email",
  consentGivenBy: "fullName",
  euTransferAllowed: "country",
};

export function clientErrors(errors: Record<string, string[]>): Record<string, string[]> {
  return Object.fromEntries(Object.entries(applicationErrors(errors)).map(([name, messages]) => [OWN_NAMES[name] ?? name, messages]));
}

export function clientStepOf(field: string): number {
  if (/^(consent|fullName|jobTitle|phone|email)/.test(field)) return 0;
  if (field.startsWith("documents")) return 2;
  if (/^(schemeCode|buyerName|reportNeededBy|notes)/.test(field)) return 3;
  return 1;
}
