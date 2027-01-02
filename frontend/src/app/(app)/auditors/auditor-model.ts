import type { Auditor, AuditorOptions, CvEntry, CvKind, EmploymentType, FeeBasis, QualificationStatus } from "@/lib/auditor-types";
import { formatDate } from "@/lib/format";

// What the auditor forms hold while they are typed, and the checks that run before saving.

export const STEPS = ["Profile", "Education and training", "Professional", "Terms and KYC", "Conflicts"];

export const EMPLOYMENT_LABELS: Record<EmploymentType, string> = { FullTime: "Full time", Freelancer: "Freelancer", Contract: "Contract" };

export const EMPLOYMENT_OPTIONS: { value: EmploymentType; label: string; sub: string }[] = [
  { value: "FullTime", label: "Full time", sub: "On our payroll" },
  { value: "Freelancer", label: "Freelancer", sub: "Works audit by audit" },
  { value: "Contract", label: "Contract", sub: "Fixed period, direct or through a firm" },
];

const FIRST_YEAR = 1960;

type CvFieldKey = "title" | "organisation" | "level" | "reference" | "year" | "from" | "to" | "hours" | "notes";

export type CvField = {
  key: CvFieldKey;
  label: string;
  /** The message when a required field is left empty. */
  required?: string;
  input?: "select" | "year" | "date" | "number";
  width?: string;
};

/** Each part of a CV: its heading, and the fields it uses out of the ones an entry can hold. */
export const CV: Record<CvKind, { title: string; list: CvList; icon: string; add: string; fileLabel: string; fields: CvField[] }> = {
  Education: {
    title: "Education",
    list: "education",
    icon: "scroll-text",
    add: "Add education",
    fileLabel: "Certificate",
    fields: [
      { key: "level", label: "Level", required: "Choose the level.", input: "select", width: "17%" },
      { key: "title", label: "Course and subject", required: "Enter the course and subject." },
      { key: "organisation", label: "College or university", required: "Enter the college or university." },
      { key: "year", label: "Year passed", required: "Enter the year passed.", input: "year", width: "11%" },
      { key: "reference", label: "Grade or %", width: "10%" },
    ],
  },
  Training: {
    title: "Other training",
    list: "training",
    icon: "list-checks",
    add: "Add training",
    fileLabel: "Certificate",
    fields: [
      { key: "title", label: "Training", required: "Enter the training." },
      { key: "organisation", label: "Given by", required: "Enter who gave the training." },
      { key: "from", label: "Completed on", required: "Choose the day it was completed.", input: "date", width: "16%" },
      { key: "hours", label: "Hours", input: "number", width: "10%" },
    ],
  },
  Certification: {
    title: "Professional certifications",
    list: "certifications",
    icon: "badge-check",
    add: "Add certification",
    fileLabel: "Certificate",
    fields: [
      { key: "title", label: "Certification", required: "Enter the certification." },
      { key: "organisation", label: "Issued by", required: "Enter who issued it." },
      { key: "reference", label: "Certificate number", width: "14%" },
      { key: "from", label: "Issued on", required: "Choose the day it was issued.", input: "date", width: "14%" },
      { key: "to", label: "Valid to", input: "date", width: "14%" },
    ],
  },
  Experience: {
    title: "Work experience",
    list: "experience",
    icon: "briefcase",
    add: "Add experience",
    fileLabel: "Proof",
    fields: [
      { key: "organisation", label: "Organisation", required: "Enter the organisation." },
      { key: "title", label: "Designation", required: "Enter the designation." },
      { key: "from", label: "From", required: "Choose the first day.", input: "date", width: "14%" },
      { key: "to", label: "To (blank if current)", input: "date", width: "14%" },
      { key: "notes", label: "Main work" },
    ],
  },
};

export const CV_KINDS: CvKind[] = ["Education", "Training", "Certification", "Experience"];

export type CvList = "education" | "training" | "certifications" | "experience";

export type CvRow = Record<CvFieldKey, string> & {
  /** Set for an entry already on record. */
  id?: string;
  file: File | null;
  /** The certificate already on file, shown until another is chosen. */
  fileName?: string | null;
};

export const blankCv = (): CvRow => ({ title: "", organisation: "", level: "", reference: "", year: "", from: "", to: "", hours: "", notes: "", file: null });

export const cvRow = (entry: CvEntry): CvRow => ({
  id: entry.id,
  title: entry.title,
  organisation: entry.organisation,
  level: entry.level ?? "",
  reference: entry.reference ?? "",
  year: entry.year === null ? "" : String(entry.year),
  from: entry.from ?? "",
  to: entry.to ?? "",
  hours: entry.hours === null ? "" : String(entry.hours),
  notes: entry.notes ?? "",
  file: null,
  fileName: entry.fileName,
});

/** The two lines an entry is shown with. */
export function cvHeadline(entry: CvEntry): [string, string] {
  const also = (text: string | null | undefined) => (text ? `, ${text}` : "");
  switch (entry.kind) {
    case "Education":
      return [`${entry.level}, ${entry.title}`, `${entry.organisation}, ${entry.year}${also(entry.reference)}`];
    case "Training":
      return [entry.title, `${entry.organisation}, ${formatDate(entry.from)}${entry.hours ? `, ${entry.hours} hours` : ""}`];
    case "Certification":
      return [entry.title, `${entry.organisation}${also(entry.reference)}, issued ${formatDate(entry.from)}${entry.to ? `, valid to ${formatDate(entry.to)}` : ""}`];
    default:
      return [`${entry.title}, ${entry.organisation}`, `${formatDate(entry.from)} to ${entry.to ? formatDate(entry.to) : "now"}${entry.notes ? `. ${entry.notes}` : ""}`];
  }
}

export function checkCv(kind: CvKind, row: CvRow, thisYear: number): Record<string, string> {
  const errors: Record<string, string> = {};
  for (const field of CV[kind].fields) {
    if (field.required && !row[field.key].trim()) errors[field.key] = field.required;
  }
  if (kind === "Education" && row.year.trim() && !(/^\d{4}$/.test(row.year.trim()) && Number(row.year) >= FIRST_YEAR && Number(row.year) <= thisYear)) {
    errors.year = `Enter a year from ${FIRST_YEAR} to ${thisYear}.`;
  }
  if (row.from && row.to && row.to < row.from) errors.to = "The end date is before the start date.";
  if (row.hours.trim() && !(/^\d+(\.\d)?$/.test(row.hours.trim()) && Number(row.hours) <= 10_000)) errors.hours = "Enter the hours, from 0 to 10,000.";
  if (badFile(row.file)) errors.file = FILE_MESSAGE;
  return errors;
}

/** One entry as the API takes it. */
export function cvLine(kind: CvKind, row: CvRow, fileKey: string | null) {
  const uses = (key: CvFieldKey) => CV[kind].fields.some((field) => field.key === key);
  const text = (key: CvFieldKey) => (uses(key) && row[key].trim() ? row[key].trim() : null);
  const number = (key: CvFieldKey) => (uses(key) && row[key].trim() ? Number(row[key]) : null);
  return {
    id: row.id ?? null,
    kind,
    title: row.title.trim(),
    organisation: row.organisation.trim(),
    level: text("level"),
    reference: text("reference"),
    year: number("year"),
    from: text("from"),
    to: text("to"),
    hours: number("hours"),
    notes: text("notes"),
    fileKey,
  };
}

export const FEE_LABELS: Record<FeeBasis, string> = { PerDay: "Per day", PerAudit: "Per audit" };

export const QUALIFICATION_LABELS: Record<QualificationStatus, string> = { Valid: "Valid", Expiring: "Expiring", Expired: "Expired" };

export const FILE_HELP = "PDF, JPG or PNG, up to 10 MB";
const FILE_MAX_BYTES = 10 * 1024 * 1024;

export type QualificationRow = {
  /** Set for a qualification already on record. */
  id?: string;
  schemeCode: string;
  registrationNumber: string;
  validFrom: string;
  validTo: string;
  file: File | null;
  /** The proof already on file, shown until another is chosen. */
  proofFileName?: string | null;
};

export type ConflictRow = { companyId: string; reason: string };

export type AuditorValues = {
  employment: string;
  firmId: string;
  contractFrom: string;
  contractTo: string;
  education: CvRow[];
  training: CvRow[];
  certifications: CvRow[];
  experience: CvRow[];
  fullName: string;
  baseCity: string;
  phone: string;
  email: string;
  languages: string[];
  regions: string[];
  qualifications: QualificationRow[];
  feeBasis: string;
  rate: string;
  rateValidFrom: string;
  rateValidTo: string;
  pan: string;
  idFile: File | null;
  kycVerified: boolean;
  termsSigned: boolean;
  ndaSigned: boolean;
  bankName: string;
  ifsc: string;
  accountNumber: string;
  conflicts: ConflictRow[];
};

export const blankQualification = (): QualificationRow => ({ schemeCode: "", registrationNumber: "", validFrom: "", validTo: "", file: null });

export function auditorValues(auditor: Auditor | undefined, options: AuditorOptions): AuditorValues {
  if (!auditor) {
    return {
      employment: "FullTime",
      firmId: "",
      contractFrom: "",
      contractTo: "",
      education: [blankCv()],
      training: [],
      certifications: [],
      experience: [],
      fullName: "",
      baseCity: "",
      phone: "",
      email: "",
      languages: options.languages.includes("English") ? ["English"] : [],
      regions: options.regions.slice(0, 1),
      qualifications: [blankQualification()],
      feeBasis: "PerDay",
      rate: "",
      rateValidFrom: "",
      rateValidTo: "",
      pan: "",
      idFile: null,
      kycVerified: false,
      termsSigned: false,
      ndaSigned: false,
      bankName: "",
      ifsc: "",
      accountNumber: "",
      conflicts: [],
    };
  }

  const rows = (kind: CvKind) => auditor.cv.filter((entry) => entry.kind === kind).map(cvRow);
  return {
    employment: auditor.employment,
    firmId: auditor.firmId ?? "",
    contractFrom: auditor.contractFrom ?? "",
    contractTo: auditor.contractTo ?? "",
    education: rows("Education"),
    training: rows("Training"),
    certifications: rows("Certification"),
    experience: rows("Experience"),
    fullName: auditor.fullName,
    baseCity: auditor.baseCity,
    phone: auditor.phone,
    email: auditor.email,
    languages: auditor.languages,
    regions: auditor.regions,
    qualifications: auditor.qualifications.map((item) => ({
      id: item.id,
      schemeCode: item.schemeCode,
      registrationNumber: item.registrationNumber,
      validFrom: item.validFrom,
      validTo: item.validTo,
      file: null,
      proofFileName: item.proofFileName,
    })),
    feeBasis: auditor.terms?.feeBasis ?? "PerDay",
    rate: auditor.terms ? String(auditor.terms.rate) : "",
    rateValidFrom: auditor.terms?.rateValidFrom ?? "",
    rateValidTo: auditor.terms?.rateValidTo ?? "",
    pan: "",
    idFile: null,
    kycVerified: auditor.onboarding?.kyc ?? false,
    termsSigned: auditor.onboarding?.terms ?? false,
    ndaSigned: auditor.onboarding?.nda ?? false,
    bankName: auditor.bank?.bankName ?? "",
    ifsc: auditor.bank?.ifsc ?? "",
    accountNumber: "",
    conflicts: auditor.conflicts.map((item) => ({ companyId: item.companyId, reason: item.reason })),
  };
}

const badFile = (file: File | null) => Boolean(file && (file.size === 0 || file.size > FILE_MAX_BYTES));
const FILE_MESSAGE = "The file must be 10 MB or smaller, and not empty.";

export function checkQualification(row: QualificationRow): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!row.schemeCode) errors.schemeCode = "Choose a scheme.";
  if (!row.registrationNumber.trim()) errors.registrationNumber = "Enter the registration number.";
  if (!row.validFrom) errors.validFrom = "Choose the start date.";
  if (!row.validTo) errors.validTo = "Choose the end date.";
  else if (row.validFrom && row.validTo <= row.validFrom) errors.validTo = "This must be after the start date.";
  if (badFile(row.file)) errors.file = FILE_MESSAGE;
  return errors;
}

/** What is stored for an auditor being edited, so a blank PAN or account number can mean "keep it". */
export type OnFile = { pan: boolean; account: boolean };

/** The mistakes on one step of the auditor form. */
export function checkStep(step: number, values: AuditorValues, onFile: OnFile, thisYear: number): Record<string, string> {
  const errors: Record<string, string> = {};
  const external = values.employment !== "FullTime";
  const cv = (kind: CvKind) =>
    values[CV[kind].list].forEach((row, index) => {
      for (const [key, message] of Object.entries(checkCv(kind, row, thisYear))) errors[`${CV[kind].list}.${index}.${key}`] = message;
    });
  if (step === 0) {
    if (!values.fullName.trim()) errors.fullName = "Enter the full name.";
    if (!values.baseCity) errors.baseCity = "Choose the base city.";
    if (!/^\+?[\dX][\dX\s-]{7,19}$/.test(values.phone.trim())) errors.phone = "Enter a mobile number like +91 98765 43210.";
    if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(values.email.trim())) errors.email = "Enter an email address like name@company.com.";
    if (!values.languages.length) errors.languages = "Choose at least one language.";
    if (!values.regions.length) errors.regions = "Choose at least one region.";
    if (values.employment === "Contract") {
      if (!values.contractFrom) errors.contractFrom = "Choose the first day of the contract.";
      if (!values.contractTo) errors.contractTo = "Choose the last day of the contract.";
      else if (values.contractFrom && values.contractTo < values.contractFrom) errors.contractTo = "The last day cannot be before the first.";
    }
  }
  if (step === 1) {
    if (!values.education.length) errors.education = "Add at least one row.";
    cv("Education");
    cv("Training");
  }
  if (step === 2) {
    if (!values.qualifications.length) errors.qualifications = "Add at least one qualification.";
    values.qualifications.forEach((row, index) => {
      for (const [key, message] of Object.entries(checkQualification(row))) errors[`qualifications.${index}.${key}`] = message;
    });
    cv("Certification");
    cv("Experience");
  }
  if (step === 3) {
    const rate = Number(values.rate);
    if (!/^\d+(\.\d{1,2})?$/.test(values.rate.trim()) || rate < 1 || rate > 1_000_000) errors.rate = "Enter a rate from 1 to 10,00,000.";
    if (external) {
      if (values.rateValidFrom && values.rateValidTo && values.rateValidTo < values.rateValidFrom) errors.rateValidTo = "The last day cannot be before the first.";
      const pan = values.pan.trim().toUpperCase();
      if (!pan && !onFile.pan) errors.pan = "Enter the PAN.";
      else if (pan && !/^[A-Z]{5}[0-9]{4}[A-Z]$/.test(pan)) errors.pan = "A PAN has 10 characters, like AABCN4821K.";
      if (badFile(values.idFile)) errors.idFile = FILE_MESSAGE;
      if (!values.bankName.trim()) errors.bankName = "Enter the bank name.";
      if (!/^[A-Za-z]{4}0[A-Za-z0-9]{6}$/.test(values.ifsc.trim())) errors.ifsc = "Enter an IFSC like SBIN0001234.";
      const account = values.accountNumber.trim();
      if (!account && !onFile.account) errors.accountNumber = "Enter the account number.";
      else if (account && !/^\d{9,18}$/.test(account)) errors.accountNumber = "An account number has 9 to 18 digits.";
    }
  }
  if (step === 4) {
    values.conflicts.forEach((row, index) => {
      if (!row.companyId) errors[`conflicts.${index}.companyId`] = "Choose a company.";
      if (!row.reason.trim()) errors[`conflicts.${index}.reason`] = "Enter the reason.";
    });
  }
  return errors;
}

/** The form as the API takes it: a JSON part named payload, and one file part per proof chosen. */
export function auditorFormData(values: AuditorValues): FormData {
  const external = values.employment !== "FullTime";
  const contract = values.employment === "Contract";
  const data = new FormData();
  // The four lists travel as one, in the order of CV_KINDS. cvErrors() relies on that order.
  const cv = CV_KINDS.flatMap((kind) => values[CV[kind].list].map((row) => ({ kind, row }))).map(({ kind, row }, index) => {
    const fileKey = row.file ? `cv-${index}` : null;
    if (row.file && fileKey) data.set(fileKey, row.file);
    return cvLine(kind, row, fileKey);
  });
  const qualifications = values.qualifications.map((row, index) => {
    const fileKey = row.file ? `proof-${index}` : null;
    if (row.file && fileKey) data.set(fileKey, row.file);
    return {
      id: row.id ?? null,
      schemeCode: row.schemeCode,
      registrationNumber: row.registrationNumber.trim(),
      validFrom: row.validFrom || null,
      validTo: row.validTo || null,
      fileKey,
    };
  });
  const payload = {
    fullName: values.fullName.trim(),
    employment: values.employment,
    firmId: contract && values.firmId ? values.firmId : null,
    contractFrom: contract && values.contractFrom ? values.contractFrom : null,
    contractTo: contract && values.contractTo ? values.contractTo : null,
    baseCity: values.baseCity,
    phone: values.phone.trim(),
    email: values.email.trim(),
    languages: values.languages,
    regions: values.regions,
    qualifications,
    cv,
    feeBasis: external ? values.feeBasis : null,
    rate: values.rate.trim() === "" ? null : Number(values.rate),
    rateValidFrom: external && values.rateValidFrom ? values.rateValidFrom : null,
    rateValidTo: external && values.rateValidTo ? values.rateValidTo : null,
    pan: external && values.pan.trim() ? values.pan.trim().toUpperCase() : null,
    kycVerified: external && values.kycVerified,
    termsSigned: external && values.termsSigned,
    ndaSigned: external && values.ndaSigned,
    bankName: external ? values.bankName.trim() : null,
    ifsc: external ? values.ifsc.trim().toUpperCase() : null,
    accountNumber: external && values.accountNumber.trim() ? values.accountNumber.trim() : null,
    conflicts: values.conflicts.map((row) => ({ companyId: row.companyId, reason: row.reason.trim() })),
  };
  data.set("payload", JSON.stringify(payload));
  if (external && values.idFile) data.set("idFile", values.idFile);
  return data;
}

const lowerFirst = (text: string) => text.charAt(0).toLowerCase() + text.slice(1);

/** Turns the field names in the API's answer into this form's field names, so each message lands on its box. */
export function auditorErrors(errors: Record<string, string[]>): Record<string, string[]> {
  const mapped: Record<string, string[]> = {};
  for (const [name, messages] of Object.entries(errors)) {
    const row = /^(Qualifications|Conflicts|Cv)\[(\d+)\]\.(.+)$/.exec(name);
    const key = row ? `${lowerFirst(row[1])}.${row[2]}.${lowerFirst(row[3])}` : lowerFirst(name);
    mapped[key] = [...(mapped[key] ?? []), ...messages];
  }
  return mapped;
}

/**
 * The API numbers CV entries across all four lists. This puts each message back on the list
 * and row it belongs to, using the values that were sent.
 */
export function cvErrors(errors: Record<string, string[]>, values: AuditorValues): Record<string, string[]> {
  const mapped: Record<string, string[]> = {};
  for (const [name, messages] of Object.entries(errors)) {
    const row = /^cv\.(\d+)\.(.+)$/.exec(name);
    let key = name;
    if (row) {
      let index = Number(row[1]);
      for (const kind of CV_KINDS) {
        const list = CV[kind].list;
        if (index < values[list].length) {
          key = `${list}.${index}.${row[2]}`;
          break;
        }
        index -= values[list].length;
      }
    }
    mapped[key] = [...(mapped[key] ?? []), ...messages];
  }
  return mapped;
}

/** The step a field is on, so a message from the server can be shown where it belongs. */
export function stepOf(field: string): number {
  if (/^(education|training)/.test(field)) return 1;
  if (/^(qualifications|certifications|experience)/.test(field)) return 2;
  if (/^(feeBasis|rate|pan|idFile|kyc|terms|nda|bankName|ifsc|accountNumber)/.test(field)) return 3;
  if (field.startsWith("conflicts")) return 4;
  return 0;
}

export type FirmValues = {
  name: string;
  city: string;
  taxId: string;
  contactName: string;
  phone: string;
  email: string;
  status: string;
  contractFrom: string;
  contractTo: string;
  file: File | null;
};

export function checkFirm(values: FirmValues): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.name.trim()) errors.name = "Enter the firm name.";
  if (!values.city.trim()) errors.city = "Enter the city.";
  if (!values.taxId.trim()) errors.taxId = "Enter the GSTIN or tax ID.";
  if (!values.contactName.trim()) errors.contactName = "Enter the contact name.";
  if (!/^\+?\d[\d\s-]{7,19}$/.test(values.phone.trim())) errors.phone = "Enter a phone number like +91 98765 43210.";
  if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(values.email.trim())) errors.email = "Enter an email address like name@company.com.";
  if (!values.contractFrom) errors.contractFrom = "Choose the first day of the contract.";
  if (!values.contractTo) errors.contractTo = "Choose the last day of the contract.";
  else if (values.contractFrom && values.contractTo < values.contractFrom) errors.contractTo = "The last day cannot be before the first.";
  if (badFile(values.file)) errors.file = FILE_MESSAGE;
  return errors;
}

export function firmFormData(values: FirmValues): FormData {
  const data = new FormData();
  for (const key of ["name", "city", "taxId", "contactName", "phone", "email", "status", "contractFrom", "contractTo"] as const) {
    data.set(key, values[key].trim());
  }
  if (values.file) data.set("file", values.file);
  return data;
}

export type LeaveValues = { label: string; from: string; to: string };

export function checkDates(values: LeaveValues, needsLabel: boolean): Record<string, string> {
  const errors: Record<string, string> = {};
  if (needsLabel && !values.label) errors.label = "Choose the type of leave.";
  if (!values.from) errors.from = "Choose the first day.";
  if (!values.to) errors.to = "Choose the last day.";
  else if (values.from && values.to < values.from) errors.to = "The last day cannot be before the first.";
  return errors;
}

export type PastAuditValues = { client: string; schemeCode: string; auditedOn: string; manDays: string; role: string; file: File | null };

export function checkPastAudit(values: PastAuditValues, today: string): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.client.trim()) errors.client = "Enter the client and place.";
  if (!values.schemeCode) errors.schemeCode = "Choose a scheme.";
  if (!values.auditedOn) errors.auditedOn = "Choose the audit date.";
  else if (values.auditedOn > today) errors.auditedOn = "Choose a day that has passed.";
  if (!/^\d+$/.test(values.manDays.trim()) || Number(values.manDays) < 1 || Number(values.manDays) > 365) errors.manDays = "Enter the man-days, from 1 to 365.";
  if (!values.role) errors.role = "Choose the role.";
  if (badFile(values.file)) errors.file = FILE_MESSAGE;
  return errors;
}
