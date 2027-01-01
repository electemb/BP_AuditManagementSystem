// The auditor pool and audit firms, as the API sends them.

export type AuditorType = "Internal" | "External";
export type AuditorStatus = "Onboarding" | "Active" | "Ended";
export type FeeBasis = "PerDay" | "PerAudit";
export type QualificationStatus = "Valid" | "Expiring" | "Expired";
export type OnboardingStep = "Kyc" | "Terms" | "Nda";

export type Qualification = {
  id: string;
  schemeCode: string;
  schemeName: string;
  registrationNumber: string;
  validFrom: string;
  validTo: string;
  proofFileName: string | null;
  status: QualificationStatus;
};

export type AuditorListItem = {
  id: string;
  fullName: string;
  type: AuditorType;
  firmId: string | null;
  firmName: string | null;
  baseCity: string;
  languages: string[];
  qualifications: Qualification[];
  status: AuditorStatus;
};

export type AuditorList = { items: AuditorListItem[]; canCreate: boolean; canUpdate: boolean };

export type Conflict = { id: string; companyId: string; companyName: string; reason: string; declaredOn: string };

export type AvailabilityPeriod = { id: string; kind: "Leave" | "Available"; label: string; from: string; to: string };

export type Auditor = {
  id: string;
  fullName: string;
  type: AuditorType;
  firmId: string | null;
  firmName: string | null;
  baseCity: string;
  languages: string[];
  regions: string[];
  /** Masked. */
  phone: string;
  /** Masked. */
  email: string;
  status: AuditorStatus;
  joinedOn: string;
  endedOn: string | null;
  endReason: string | null;
  /** Null for an employee. */
  onboarding: { kyc: boolean; terms: boolean; nda: boolean; bank: boolean } | null;
  qualifications: Qualification[];
  conflicts: Conflict[];
  availability: AvailabilityPeriod[];
  /** Null when the reader may not see fees. */
  terms: {
    feeBasis: FeeBasis;
    rate: number;
    currency: string;
    rateValidFrom: string | null;
    rateValidTo: string | null;
    /** Masked. */
    pan: string | null;
    panOnFile: boolean;
    idFileName: string | null;
  } | null;
  /** Null when the reader may not see bank details, or none are on file. */
  bank: { bankName: string; accountNumber: string; ifsc: string } | null;
  maySeeBank: boolean;
  can: { update: boolean; revealContact: boolean; revealPan: boolean; revealAccount: boolean; openIdDocument: boolean };
};

export type AuditorOptions = {
  cities: string[];
  languages: string[];
  regions: string[];
  leaveTypes: string[];
  schemes: { code: string; name: string }[];
  firms: { id: string; name: string; city: string }[];
  companies: { id: string; name: string }[];
  today: string;
};

export type AuditFirm = {
  id: string;
  name: string;
  city: string;
  taxId: string;
  contactName: string;
  phone: string;
  email: string;
  status: "Active" | "Ended";
  contractFrom: string;
  contractTo: string;
  contractFileName: string | null;
  auditors: { id: string; fullName: string; baseCity: string; status: AuditorStatus }[];
};

export type AuditFirmList = { items: AuditFirm[]; canCreate: boolean; canUpdate: boolean; today: string };
