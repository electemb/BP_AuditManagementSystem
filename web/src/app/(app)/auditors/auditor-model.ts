import type { Auditor, AuditorOptions, FeeBasis, QualificationStatus } from "@/lib/auditor-types";

// What the auditor forms hold while they are typed, and the checks that run before saving.

export const STEPS = ["Profile", "Qualifications", "Terms and KYC", "Conflicts"];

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
  type: string;
  firmId: string;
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
      type: "External",
      firmId: "",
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

  return {
    type: auditor.type,
    firmId: auditor.firmId ?? "",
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
export function checkStep(step: number, values: AuditorValues, onFile: OnFile): Record<string, string> {
  const errors: Record<string, string> = {};
  const external = values.type === "External";
  if (step === 0) {
    if (!values.fullName.trim()) errors.fullName = "Enter the full name.";
    if (!values.baseCity) errors.baseCity = "Choose the base city.";
    if (!/^\+?[\dX][\dX\s-]{7,19}$/.test(values.phone.trim())) errors.phone = "Enter a mobile number like +91 98765 43210.";
    if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(values.email.trim())) errors.email = "Enter an email address like name@company.com.";
    if (!values.languages.length) errors.languages = "Choose at least one language.";
    if (!values.regions.length) errors.regions = "Choose at least one region.";
  }
  if (step === 1) {
    if (!values.qualifications.length) errors.qualifications = "Add at least one qualification.";
    values.qualifications.forEach((row, index) => {
      for (const [key, message] of Object.entries(checkQualification(row))) errors[`qualifications.${index}.${key}`] = message;
    });
  }
  if (step === 2) {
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
  if (step === 3) {
    values.conflicts.forEach((row, index) => {
      if (!row.companyId) errors[`conflicts.${index}.companyId`] = "Choose a company.";
      if (!row.reason.trim()) errors[`conflicts.${index}.reason`] = "Enter the reason.";
    });
  }
  return errors;
}

/** The form as the API takes it: a JSON part named payload, and one file part per proof chosen. */
export function auditorFormData(values: AuditorValues): FormData {
  const external = values.type === "External";
  const data = new FormData();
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
    type: values.type,
    firmId: external && values.firmId ? values.firmId : null,
    baseCity: values.baseCity,
    phone: values.phone.trim(),
    email: values.email.trim(),
    languages: values.languages,
    regions: values.regions,
    qualifications,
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
    const row = /^(Qualifications|Conflicts)\[(\d+)\]\.(.+)$/.exec(name);
    const key = row ? `${lowerFirst(row[1])}.${row[2]}.${lowerFirst(row[3])}` : lowerFirst(name);
    mapped[key] = [...(mapped[key] ?? []), ...messages];
  }
  return mapped;
}

/** The step a field is on, so a message from the server can be shown where it belongs. */
export function stepOf(field: string): number {
  if (field.startsWith("qualifications")) return 1;
  if (/^(feeBasis|rate|pan|idFile|kyc|terms|nda|bankName|ifsc|accountNumber)/.test(field)) return 2;
  if (field.startsWith("conflicts")) return 3;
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
