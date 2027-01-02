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

export type AllocationSettings = { rotationMonths: number; offerExpiryHours: number; checkInRadiusMetres: number; canEdit: boolean };

/** An offer as the auditor it was sent to sees it. Only an announced audit shows its day before it is accepted. */
export type MyOffer = {
  id: string;
  number: string;
  facilityName: string;
  companyName: string;
  city: string | null;
  schemeName: string;
  manDays: number;
  communication: Communication;
  firstDay: string | null;
  lastDay: string | null;
  windowFrom: string | null;
  windowTo: string | null;
  /** Null for a full-time auditor. */
  fee: number | null;
  currency: string;
  distanceKm: number | null;
  sentOn: string;
  expiresAt: string;
  note: string | null;
  status: OfferStatus;
  reason: string | null;
};

/** An audit the auditor has accepted, with its exact day. */
export type MyAudit = {
  auditId: string;
  number: string;
  facilityName: string;
  companyName: string;
  schemeName: string;
  address: string | null;
  latitude: number | null;
  longitude: number | null;
  communication: Communication;
  firstDay: string;
  lastDay: string;
  manDays: number;
  status: AuditStatus;
};

export type MyWork = {
  offers: MyOffer[];
  booked: MyAudit[];
  /** Audits after fieldwork that are not closed, latest first. */
  toComplete: MyAudit[];
  closed: MyAudit[];
  external: boolean;
  conductAccepted: boolean;
  baseCity: string;
  declineReasons: string[];
  today: string;
  checkInRadiusMetres: number;
};

// ---------- Visits and expenses ----------

/** How an arrival was recorded. Pending until there is one. */
export type VisitState = "Pending" | "Manual" | "Outside" | "Within" | "NoPin";

export type VisitLine = {
  auditId: string;
  number: string;
  companyName: string;
  facilityName: string;
  auditorId: string | null;
  auditorName: string;
  date: AuditDateView;
  checkInAt: string | null;
  checkOutAt: string | null;
  daysOnSite: number | null;
  distanceMetres: number | null;
  state: VisitState;
};

export type VisitList = { items: VisitLine[]; radiusMetres: number; canConfirm: boolean };

export type VisitView = {
  checkInAt: string;
  checkOutAt: string | null;
  recordedBy: string;
  manual: boolean;
  manualReason: string | null;
  distanceMetres: number | null;
  outside: boolean;
  checkOutBy: string | null;
  checkOutReason: string | null;
};

export type ExpenseType = "Travel" | "Food" | "Lodging";
export type ExpenseStatus = "Submitted" | "Approved" | "Rejected";

export type ExpenseLine = {
  id: string;
  number: string;
  auditId: string;
  auditNumber: string;
  companyName: string;
  facilityName: string;
  auditorId: string;
  auditorName: string;
  type: ExpenseType;
  from: string | null;
  to: string | null;
  kilometres: number | null;
  spentOn: string;
  amount: number;
  currency: string;
  description: string;
  receiptFileName: string;
  status: ExpenseStatus;
  reason: string | null;
};

export type ExpenseList = { items: ExpenseLine[]; canApprove: boolean };

export type AuditStatus = "ReadyToSchedule" | "Scheduled" | "InProgress" | "FieldworkDone" | "UnderReview" | "Returned" | "SubmittedOnPortal" | "ReportReleased" | "FindingsOpen" | "Closed" | "Cancelled";

/** One audit with its visit and claims, for the office and for the auditor who has it. */
export type AuditVisit = {
  auditId: string;
  number: string;
  status: AuditStatus;
  facilityName: string;
  companyName: string;
  schemeName: string;
  address: string | null;
  latitude: number | null;
  longitude: number | null;
  manDays: number;
  communication: Communication | null;
  date: AuditDateView;
  auditorName: string | null;
  visit: VisitView | null;
  /** Null when the reader may not see expenses. */
  expenses: ExpenseLine[] | null;
  radiusMetres: number;
  today: string;
  can: { confirm: boolean; confirmFieldwork: boolean; approve: boolean; mine: boolean; checkIn: boolean; checkOut: boolean; addExpense: boolean };
};

export type MyVisit = {
  auditId: string;
  number: string;
  facilityName: string;
  companyName: string;
  latitude: number | null;
  longitude: number | null;
  firstDay: string;
  checkInAt: string | null;
  checkOutAt: string | null;
  state: VisitState;
};

export type MyVisits = { onSite: MyVisit[]; due: MyVisit[]; next: MyVisit | null; earlier: MyVisit[]; radiusMetres: number; today: string };

export type ExpenseAuditOption = { auditId: string; facilityName: string; number: string; firstDay: string };

export type MyExpenses = { items: ExpenseLine[]; audits: ExpenseAuditOption[]; today: string };

// ---------- All audits and the calendar ----------

export type AuditListItem = {
  auditId: string;
  number: string;
  companyName: string;
  facilityName: string;
  schemeName: string;
  communication: Communication | null;
  date: AuditDateView;
  auditorId: string | null;
  auditorName: string | null;
  manDays: number;
  status: AuditStatus;
  /** The day the advance was in and the audit could be planned. */
  openedOn: string;
  /** Counted on the list of all audits only, not on the calendar. */
  timesRescheduled: number;
  /** Null when there is none, or this reader may not see it yet. */
  portalReference: string | null;
};

export type AuditList = { items: AuditListItem[]; canUpdate: boolean };

export type LinkedRecord = { id: string; number: string; status: string | null };

export type AuditEventKind =
  | "ReadyToSchedule"
  | "Scheduled"
  | "Rescheduled"
  | "Reassigned"
  | "InProgress"
  | "FieldworkDone"
  | "UnderReview"
  | "Returned"
  | "ReviewApproved"
  | "SubmittedOnPortal"
  | "ReportReleased"
  | "FindingsOpen"
  | "Closed"
  | "Cancelled";

export type AuditHistoryLine = { kind: AuditEventKind; detail: string | null; requestedBy: string | null; charge: number | null; at: string };

/** One audit from payment to closure, with what this reader may see of it. */
export type AuditDetail = {
  auditId: string;
  number: string;
  status: AuditStatus;
  companyName: string;
  schemeName: string;
  communication: Communication | null;
  date: AuditDateView;
  manDays: number;
  auditorId: string | null;
  auditorName: string | null;
  auditorEmployment: string | null;
  clientConfirmed: boolean;
  timesRescheduled: number;
  /** The scheme asks for an internal review before portal submission. */
  reviewNeeded: boolean;
  facility: {
    facilityId: string;
    name: string;
    companyId: string;
    companyLegalName: string;
    address: string | null;
    workers: number;
    processes: string[];
    contact: { contactId: string; name: string; phone: string } | null;
    linked: boolean;
  };
  links: { enrollment: LinkedRecord | null; quotation: LinkedRecord | null; proforma: LinkedRecord | null; invoice: LinkedRecord | null };
  research: { risk: string; decision: string | null; conditions: string | null } | null;
  /** Null when this reader may not see offers. */
  offers: OfferLine[] | null;
  history: AuditHistoryLine[];
  edit: AuditDates | null;
  closedDays: { from: string; to: string; reason: string | null }[];
  today: string;
  can: { allocate: boolean; reschedule: boolean; reassign: boolean; cancel: boolean; setSecretDates: boolean };
};

export type CalendarPeriod = { from: string; to: string };

export type CalendarAuditor = {
  auditorId: string;
  name: string;
  employment: string;
  leave: CalendarPeriod[];
  /** The whole range of an audit whose day is sealed for this reader. */
  busy: CalendarPeriod[];
};

export type AuditCalendar = { today: string; audits: AuditListItem[]; auditors: CalendarAuditor[] };

// ---------- Internal review ----------

export type ReviewStatus = "InReview" | "Returned" | "Approved";

export type ReviewLine = {
  auditId: string;
  number: string;
  companyName: string;
  facilityName: string;
  schemeName: string;
  auditorName: string;
  sentAt: string;
  reviewerName: string;
  visit: VisitState;
  timesReturned: number;
  status: ReviewStatus;
};

export type ReviewList = { items: ReviewLine[]; radiusMetres: number };

/** The internal review of one audit, where its record is on the portal, and what this reader may do next. */
export type AuditReview = {
  auditId: string;
  needed: boolean;
  portal: { portalName: string; portalUrl: string; reference: string | null; link: string | null };
  review: {
    status: ReviewStatus;
    sentAt: string;
    sentBy: string;
    reviewerName: string;
    note: string | null;
    draftFileName: string | null;
    timesReturned: number;
    comments: string | null;
    decidedAt: string | null;
  } | null;
  checks: string[];
  /** Only when the check-in was too far from the facility pin. */
  distanceMetres: number | null;
  /** Only when Operations confirmed the visit. */
  manualReason: string | null;
  reviewers: { id: string; name: string }[];
  can: { send: boolean; decide: boolean; ownAudit: boolean };
};

// ---------- Portal tracking ----------

/** One audit on the portal tracking list. */
export type PortalLine = {
  auditId: string;
  number: string;
  companyName: string;
  facilityName: string;
  schemeName: string;
  auditorName: string;
  status: AuditStatus;
  portalName: string;
  portalUrl: string;
  reference: string | null;
  link: string | null;
  /** The stages of the scheme, in order. */
  stages: string[];
  /** The place of the stage reached, from 0. Null without a reference. */
  stage: number | null;
  lastUpdateOn: string | null;
  late: boolean;
  submittedOn: string | null;
  publishedOn: string | null;
};

export type PortalList = { items: PortalLine[]; canUpdate: boolean; today: string };

export type ReleaseMethod = "SecureLink" | "PortalNotice";

/** The record of one audit on the portal, and what this reader may do next. */
export type AuditPortal = {
  auditId: string;
  schemeName: string;
  portalName: string;
  portalUrl: string;
  reference: string | null;
  link: string | null;
  stages: { name: string; reached: boolean; reachedOn: string | null }[];
  stage: number | null;
  lastUpdateOn: string | null;
  /** Days without an update, when that is more than the scheme allows. */
  lateDays: number | null;
  lateAfterDays: number;
  submittedOn: string | null;
  publishedOn: string | null;
  storesReport: boolean;
  reportFileName: string | null;
  releasedThrough: ReleaseMethod | null;
  linkExpiresAt: string | null;
  firstDay: string | null;
  today: string;
  can: { editReference: boolean; updateStage: boolean; submit: boolean; release: boolean; newLink: boolean };
  /** The secret of the client's link. Only in answer to the request that made it. */
  linkToken: string | null;
};

/** What a client sees on their link to the report. */
export type ClientReport = {
  schemeName: string;
  facilityName: string;
  portalName: string;
  reference: string;
  publishedOn: string;
  fileName: string;
  expiresAt: string;
  /** What the facility has to correct on the portal, first due first. */
  findings: { title: string; severity: string; dueOn: string; status: FindingStatus; overdue: boolean }[];
};

// ---------- Findings ----------

export type FindingStatus = "Open" | "Submitted" | "Closed";

/** One finding. The full text and the facility's answer stay on the portal. */
export type FindingLine = {
  id: string;
  number: string;
  auditId: string;
  auditNumber: string;
  companyName: string;
  facilityName: string;
  schemeName: string;
  reference: string;
  /** The audit's record on the portal. */
  link: string;
  title: string;
  severity: string;
  raisedOn: string;
  dueOn: string;
  status: FindingStatus;
  overdue: boolean;
  closedOn: string | null;
  canChange: boolean;
};

export type FindingList = {
  items: FindingLine[];
  /** Audits a finding can be added to. Empty for a reader who may not. */
  audits: { auditId: string; number: string; companyName: string; facilityName: string }[];
  canUpdate: boolean;
  today: string;
};

/** The findings of one audit, and what is needed to add another. */
export type AuditFindings = {
  auditId: string;
  auditNumber: string;
  schemeName: string;
  portalName: string;
  released: boolean;
  nextReference: string;
  publishedOn: string | null;
  /** The days count from the day the report was published. */
  severities: { name: string; days: number }[];
  items: FindingLine[];
  can: { add: boolean; close: boolean };
  today: string;
};

// ---------- Schemes ----------

/** An audit scheme and the rules for its audits. */
export type Scheme = {
  id: string;
  code: string;
  name: string;
  portalName: string;
  portalUrl: string;
  /** What the portal calls a facility's ID. */
  facilityIdLabel: string;
  qualification: string;
  status: "Draft" | "Live";
  reviewRequired: boolean;
  storesReport: boolean;
  lateAfterDays: number;
  severities: { name: string; days: number }[];
  stages: string[];
  audits: number;
};

export type SchemeList = { items: Scheme[]; canManage: boolean };

// ---------- Auditor payables ----------

export type PayableStatus = "Raised" | "Approved" | "Paid";

/** What one auditor is owed for one audit, in rupees. */
export type PayableLine = {
  id: string;
  number: string;
  auditId: string;
  auditNumber: string;
  facilityName: string;
  companyName: string;
  scheme: string;
  auditorId: string;
  auditorName: string;
  external: boolean;
  raisedOn: string;
  fee: number;
  /** Approved claims. They can still change until the payable is approved. */
  expenses: number;
  taxDeducted: number;
  net: number;
  currency: string;
  /** Claims not decided yet. While there are any, the payable cannot be approved. */
  waitingClaims: number;
  status: PayableStatus;
  paidOn: string | null;
  reference: string | null;
};

export type PayableRights = { approve: boolean; pay: boolean; margin: boolean };

export type PayableList = { items: PayableLine[]; can: PayableRights };

export type PayoutMode = "Neft" | "Rtgs" | "Upi" | "Cheque";

export type PayableDetail = {
  payable: PayableLine;
  manDays: number;
  /** Null for an employee. */
  rate: number | null;
  perAudit: boolean;
  mode: PayoutMode | null;
  claims: ExpenseLine[];
  suggestedTax: number;
  today: string;
  can: PayableRights;
};

/** What one audit earned and cost. Costs are in rupees; the margin is null when the client pays in another currency. */
export type MarginLine = {
  auditId: string;
  auditNumber: string;
  companyName: string;
  scheme: string;
  auditorName: string;
  external: boolean;
  currency: string;
  revenue: number;
  fee: number;
  expenses: number;
  margin: number | null;
  marginPercent: number | null;
};
