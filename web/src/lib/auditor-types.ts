// The auditor pool and audit firms, as the API sends them.

export type AuditorType = "Internal" | "External";
export type EmploymentType = "FullTime" | "Freelancer" | "Contract";
export type CvKind = "Education" | "Training" | "Certification" | "Experience";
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

/** One line of a CV. Which fields are filled depends on the kind. */
export type CvEntry = {
  id: string;
  kind: CvKind;
  /** The course, the training, the certification or the designation. */
  title: string;
  /** The college, who gave the training, who issued the certificate or the employer. */
  organisation: string;
  level: string | null;
  /** The grade for education; the certificate number for a certification. */
  reference: string | null;
  year: number | null;
  from: string | null;
  to: string | null;
  hours: number | null;
  notes: string | null;
  fileName: string | null;
};

/** An audit done before joining the pool. */
export type PastAudit = {
  id: string;
  client: string;
  schemeCode: string;
  schemeName: string;
  auditedOn: string;
  manDays: number;
  role: string;
  proofFileName: string | null;
};

export type AuditorListItem = {
  id: string;
  fullName: string;
  type: AuditorType;
  employment: EmploymentType;
  conductAccepted: boolean;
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
  employment: EmploymentType;
  contractFrom: string | null;
  contractTo: string | null;
  /** When the code of conduct now in force was accepted. Null while that is pending. */
  conductAcceptedAt: string | null;
  cv: CvEntry[];
  pastAudits: PastAudit[];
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
  can: { update: boolean; revealContact: boolean; revealPan: boolean; revealAccount: boolean; openIdDocument: boolean; seeHistory: boolean };
};

export type AuditorOptions = {
  cities: string[];
  languages: string[];
  regions: string[];
  leaveTypes: string[];
  educationLevels: string[];
  pastAuditRoles: string[];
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

export type ConductAcceptance = { auditorId: string; fullName: string; employment: EmploymentType; acceptedAt: string | null };

/** The code of conduct in force, with who has accepted it. */
export type Conduct = {
  version: string;
  inForceFrom: string;
  sections: { heading: string; text: string }[];
  /** Empty for an auditor reading their own copy. */
  acceptances: ConductAcceptance[];
  /** The reader's own acceptance, when the reader is an auditor. */
  mine: ConductAcceptance | null;
  canPublish: boolean;
  canRemind: boolean;
};
