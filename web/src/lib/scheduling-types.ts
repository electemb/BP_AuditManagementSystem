// Allocation and offers, as the API sends them.

export type Communication = "Announced" | "SemiAnnounced" | "Unannounced";
export type OfferStatus = "Offered" | "Accepted" | "Declined" | "Expired" | "Withdrawn";

/** The dates of an audit as this reader may see them. When sealed, the exact days are null. */
export type AuditDateView = {
  set: boolean;
  sealed: boolean;
  firstDay: string | null;
  lastDay: string | null;
  windowFrom: string | null;
  windowTo: string | null;
};

export type AllocationRights = { setDates: boolean; setSecretDates: boolean; allocate: boolean; updateOffers: boolean };

export type AllocationListItem = {
  auditId: string;
  number: string;
  facilityName: string;
  companyName: string;
  schemeName: string;
  stage: "SetDates" | "ChooseAuditor" | "Offered";
};

export type AllocationList = { items: AllocationListItem[]; can: AllocationRights };

export type RuleLine = { passed: boolean; rule: string; detail: string };

export type Candidate = {
  auditorId: string;
  name: string;
  type: "Internal" | "External";
  /** Full time, Freelancer or Contract. */
  employment: string;
  firmName: string | null;
  baseCity: string;
  eligible: boolean;
  distanceKm: number | null;
  localLanguage: string | null;
  speaksLocal: boolean;
  cost: number;
  fee: number;
  earlierReply: "Declined" | "Expired" | null;
  rules: RuleLine[];
};

export type OfferLine = {
  id: string;
  number: string;
  auditId: string;
  auditNumber: string;
  companyName: string;
  facilityName: string;
  schemeName: string;
  auditorId: string;
  auditorName: string;
  auditorType: "Internal" | "External";
  /** Full time, Freelancer or Contract. */
  employment: string;
  sentOn: string;
  expiresAt: string;
  fee: number;
  currency: string;
  sentBy: string[];
  status: OfferStatus;
  reason: string | null;
  auditOpen: boolean;
};

export type AuditDates = { communication: Communication; windowFrom: string | null; windowTo: string | null; firstDay: string; clientConfirmed: boolean };

export type AllocationDetail = {
  auditId: string;
  number: string;
  status: "ReadyToSchedule" | "Scheduled" | "Cancelled";
  companyId: string;
  companyName: string;
  companyLegalName: string;
  facilityName: string;
  city: string | null;
  schemeName: string;
  manDays: number;
  communication: Communication | null;
  date: AuditDateView;
  clientConfirmed: boolean;
  /** Null when no date is set, or this reader may not see it. */
  edit: AuditDates | null;
  closedDays: { from: string; to: string; reason: string | null }[];
  openOffer: OfferLine | null;
  candidates: Candidate[];
  offers: OfferLine[];
  today: string;
  offerExpiryHours: number;
  can: AllocationRights;
};

export type OfferList = { items: OfferLine[]; canCreate: boolean; canUpdate: boolean };

export type AllocationSettings = { rotationMonths: number; offerExpiryHours: number; canEdit: boolean };
