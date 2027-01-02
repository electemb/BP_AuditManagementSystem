// Shapes of the clients module's API responses. They mirror Crm.Clients.Contracts.

export type LeadStage = "New" | "Contacted" | "Qualified" | "Converted" | "Lost";

export type LeadActivity = { id: string; type: "Call" | "Meeting" | "Note"; occurredOn: string; summary: string; recordedByName: string | null };

export type Lead = {
  id: string;
  businessName: string;
  schemeCode: string | null;
  source: string | null;
  country: string | null;
  city: string | null;
  workers: number | null;
  estimatedValue: number | null;
  contactName: string | null;
  jobTitle: string | null;
  /** Masked. */
  phone: string;
  /** Masked. */
  email: string;
  canUnmask: boolean;
  ownerId: string | null;
  ownerName: string | null;
  stage: LeadStage;
  lostReason: string | null;
  nextFollowUpOn: string | null;
  notes: string | null;
  consentAt: string;
  consentNoticeVersion: string;
  createdAt: string;
  activities: LeadActivity[] | null;
};

export type PortalId = { schemeCode: string; value: string | null };
export type Blackout = { startsOn: string; endsOn: string; reason: string | null };

export type Facility = {
  id: string;
  companyId: string;
  companyName: string;
  name: string;
  city: string | null;
  type: string | null;
  workers: number;
  wastewaterTreatedOnSite: boolean;
  portalIds: PortalId[];
  products: string | null;
  manDays: number;
  processes: string[];
  address: string | null;
  postalCode: string | null;
  latitude: number | null;
  longitude: number | null;
  blackouts: Blackout[];
};

export type CompanyListItem = {
  id: string;
  legalName: string;
  tradeName: string;
  relationship: "Factory" | "Brand";
  taxId: string | null;
  country: string;
  state: string | null;
  city: string | null;
  website: string | null;
  euTransferAllowed: boolean;
  facilityCount: number;
  risk: "Pending" | "Low" | "Medium" | "High";
  status: "Active" | "Inactive";
  ownerId: string | null;
  ownerName: string | null;
  dataRegion: "India" | "EuropeanUnion";
  clientSince: string;
  kycExpiring: boolean;
};

export type Contact = { id: string; fullName: string; role: string | null; phone: string; email: string };

/** A KYC document that has expired or soon will. */
export type ExpiringKyc = { id: string; companyId: string; companyName: string; type: string; expiresOn: string };

export type KycDocument = {
  id: string;
  type: string;
  fileName: string;
  /** Masked. */
  number: string;
  issuedOn: string | null;
  expiresOn: string | null;
  verifiedByName: string | null;
  verifiedAt: string | null;
  status: "Pending" | "Verified" | "Expiring" | "Overdue";
};

export type Company = Omit<CompanyListItem, "facilityCount" | "kycExpiring"> & {
  canUnmask: boolean;
  canOpenKyc: boolean;
  contacts: Contact[];
  kycDocuments: KycDocument[];
  facilities: Facility[];
  consents: Consent[];
};

export type ConsentPurpose = "AuditServices" | "ShareReportWithBrand" | "Marketing";

export type Consent = { id: string; purpose: ConsentPurpose; subjectName: string; channel: string; noticeVersion: string; grantedAt: string; withdrawnAt: string | null };

export const CONSENT_LABELS: Record<ConsentPurpose, string> = {
  AuditServices: "Audit services",
  ShareReportWithBrand: "Share report with brand",
  Marketing: "Marketing",
};

export type EnrollmentStatus = "Draft" | "Submitted" | "UnderResearch" | "OnHold" | "Approved" | "Rejected";
export type EnrollmentSource = "Lead" | "ExistingClient" | "ClientLink";

export type EnrollmentListItem = {
  id: string;
  number: string;
  companyId: string;
  companyName: string;
  facilityId: string;
  facilityName: string;
  schemeCode: string;
  schemeName: string;
  payingCompanyId: string;
  source: EnrollmentSource;
  submittedOn: string | null;
  ownerId: string | null;
  ownerName: string | null;
  status: EnrollmentStatus;
  scopeNotes: string | null;
  /** Research has started, so the facility, scheme and paying party are fixed. */
  isLocked: boolean;
  canBePutOnHold: boolean;
};

export type Enrollment = {
  summary: EnrollmentListItem;
  companyLegalName: string;
  payingCompanyName: string;
  holdReason: string | null;
  /** Where it returns to when it is resumed. */
  statusBeforeHold: EnrollmentStatus | null;
  workers: number;
  processes: string[];
  portalIdLabel: string;
  portalIdValue: string | null;
  preferredFrom: string | null;
  preferredTo: string | null;
  lastAuditOn: string | null;
  buyerName: string | null;
  reportNeededBy: string | null;
  canOpenKyc: boolean;
  kycDocuments: KycDocument[];
  consents: Consent[];
  /** The research on this enrollment, once it has started and the user may see at least its result. */
  research: { id: string; status: ResearchStatus; canOpen: boolean } | null;
  /** The quotation made for this enrollment, for those who may read quotations. */
  quotation: { id: string; number: string; status: QuotationStatus } | null;
};

/** Open and AwaitingApproval while it is being worked on; afterwards, the decision. */
export type ResearchStatus = "Open" | "AwaitingApproval" | ResearchDecision;
export type ResearchDecision = "Go" | "GoWithConditions" | "NoGo";
export type ResearchRisk = "Pending" | "Low" | "Medium" | "High";
export type ResearchSeverity = "None" | "Low" | "Medium" | "High";

export type ResearchListItem = {
  id: string;
  number: string;
  enrollmentId: string;
  enrollmentNumber: string;
  companyId: string;
  companyName: string;
  schemeName: string;
  /** Empty for someone who may see only the result. */
  checksDone: number | null;
  checksTotal: number;
  /** Empty for someone who may see only the result. */
  risk: ResearchRisk | null;
  status: ResearchStatus;
  decidedOn: string | null;
  /** Decided more than 12 months ago, so it must be redone before a new audit. */
  isOlderThanAllowed: boolean;
};

export type ResearchCheck = {
  category: string;
  label: string;
  source: string | null;
  checkedOn: string | null;
  finding: string | null;
  /** Empty until the check is recorded. */
  severity: ResearchSeverity | null;
  checkedByName: string | null;
  fileName: string | null;
};

export type ResearchFile = {
  summary: ResearchListItem;
  companyLegalName: string;
  facilityName: string;
  enrollmentOnHold: boolean;
  checks: ResearchCheck[];
  /** The decision made, or the one proposed to the Reviewer. */
  decision: ResearchDecision | null;
  conditions: string | null;
  reason: string | null;
  recordedByName: string | null;
  approvedByName: string | null;
  /** What the Reviewer asked for when the file was last sent back. */
  returnReason: string | null;
  canEdit: boolean;
  canApprove: boolean;
};

export type EnrollmentLink = { id: string; token: string; contactName: string; expiresAt: string };

/** What the client's own form is given. */
export type ClientEnrollmentForm = {
  contactName: string;
  email: string;
  schemeCode: string;
  schemes: Scheme[];
  countries: string[];
  indianStates: string[];
  kycDocumentTypes: string[];
  facilityTypes: string[];
  processes: string[];
  privacyNoticeVersion: string;
};

export type Scheme = { code: string; name: string; portalName: string; facilityIdLabel: string; isLive: boolean };

export type ClientOptions = {
  owners: { id: string; name: string }[];
  schemes: Scheme[];
  companies: { id: string; name: string; relationship: "Factory" | "Brand" }[];
  leadSources: string[];
  lostReasons: string[];
  countries: string[];
  indianStates: string[];
  euCountries: string[];
  contactRoles: string[];
  kycDocumentTypes: string[];
  facilityTypes: string[];
  processes: string[];
  consentChannels: string[];
  privacyNoticeVersion: string;
};

/** What each screen may offer the signed-in user. The API enforces the same rules. */
export type ClientRights = {
  create: boolean;
  update: boolean;
  verifyKyc: boolean;
  /** May start an enrollment. On the lead screens this is a different permission from creating leads. */
  enroll: boolean;
  /** May start the research on a submitted enrollment. */
  startResearch: boolean;
  /** May make a quotation for an approved enrollment. */
  quote: boolean;
  userId: string;
};

// ---------- Quotations, agreements and rate cards ----------

export type Currency = "INR" | "USD";
export type QuotationStatus = "Draft" | "Sent" | "Negotiation" | "Accepted" | "Rejected" | "Expired";
export type TaxTreatment = "Export" | "IntraState" | "InterState";
export type QuotationTax = { treatment: TaxTreatment; ratePercent: number };
export type FeeLine = { item: string; quantity: number; rate: number };

export type BusinessProfile = {
  appName: string;
  /** Null while the built-in logo is in use. */
  logoFileName: string | null;
  tradingName: string;
  legalName: string;
  gstin: string;
  pan: string;
  state: string;
  phone: string;
  email: string;
  address: string;
  advancePercent: number;
  discountLimitPercent: number;
  gstRatePercent: number;
  sacCode: string;
  lutNumber: string;
  updatedAt: string | null;
  states: string[];
};

export type SizeBand = { workersUpTo: number; manDays: number };

export type RateCard = {
  id: string;
  schemeCode: string;
  schemeName: string;
  region: "India" | "International";
  currency: Currency;
  dayRate: number;
  reportFee: number;
  lodgingPerNight: number;
  portalFee: number;
  validFrom: string;
  validTo: string;
  bands: SizeBand[];
};

/** An approved enrollment a quotation can be made for, with the fees its rate card gives. */
export type QuotableEnrollment = {
  enrollmentId: string;
  number: string;
  companyName: string;
  facilityName: string;
  schemeName: string;
  currency: Currency;
  conditions: string | null;
  hasRateCard: boolean;
  fees: FeeLine[];
  tax: QuotationTax;
};

export type QuotationOptions = {
  enrollments: QuotableEnrollment[];
  discountLimitPercent: number;
  maxDiscountPercent: number;
  today: string;
  defaultValidDays: number;
};

export type QuotationListItem = {
  id: string;
  number: string;
  revision: number;
  enrollmentId: string;
  companyId: string;
  companyName: string;
  facilityName: string;
  schemeName: string;
  currency: Currency;
  quotedOn: string;
  validUntil: string;
  discountPercent: number;
  total: number;
  status: QuotationStatus;
  ownerId: string | null;
  ownerName: string | null;
  needsDiscountApproval: boolean;
};

export type QuotationAmounts = { subtotal: number; discountAmount: number; net: number; tax: QuotationTax; taxAmount: number; total: number };

/** Who and what a quotation or agreement is printed for. */
export type DocumentParties = {
  organisation: { name: string; address: string; gstin: string; pan: string; email: string; phone: string };
  billTo: { name: string; address: string | null; region: string; taxLabel: string; taxId: string | null };
  audit: { schemeName: string; portalName: string; facilityName: string; place: string; supplyLine: string };
  sacCode: string;
};

export type AgreementStatus = "AwaitingClient" | "Signed" | "Withdrawn";

export type Quotation = {
  summary: QuotationListItem;
  enrollmentNumber: string;
  companyLegalName: string;
  lines: (FeeLine & { amount: number })[];
  amounts: QuotationAmounts;
  discountReason: string | null;
  discountApproval: "NotNeeded" | "Needed" | "Approved";
  discountLimitPercent: number;
  /** The note on the current revision. */
  note: string | null;
  revisions: { revision: number; madeAt: string; madeBy: string | null; note: string | null; netAmount: number }[];
  document: DocumentParties;
  advancePercent: number;
  conditions: string | null;
  rejectedReason: string | null;
  sentAt: string | null;
  sentChannel: string | null;
  sentTo: string | null;
  agreement: { id: string; number: string; status: AgreementStatus } | null;
  contacts: { id: string; name: string; role: string | null; hasEmail: boolean }[];
  can: { edit: boolean; delete: boolean; send: boolean; approveDiscount: boolean; reject: boolean; revise: boolean; accept: boolean };
};

export type AgreementListItem = {
  id: string;
  number: string;
  quotationId: string;
  quotationNumber: string;
  companyId: string;
  companyName: string;
  facilityName: string;
  schemeName: string;
  currency: Currency;
  value: number;
  signedOn: string | null;
  status: AgreementStatus;
};

/** What the agreement's wording is filled from, copied when the agreement was made. */
export type AgreementTerms = {
  templateVersion: string;
  parties: DocumentParties;
  quotationNumber: string;
  clientLegalName: string;
  ownerName: string;
  manDays: number;
  currency: Currency;
  netAmount: number;
  taxAmount: number;
  totalAmount: number;
  dataRegion: string;
  privacyNoticeVersion: string;
};

export type Agreement = {
  summary: AgreementListItem;
  terms: AgreementTerms;
  method: "ESignature" | "SignedCopy";
  signatoryName: string;
  agreementDate: string;
  advancePercent: number;
  signedByName: string | null;
  signedFileName: string | null;
  enrollmentId: string;
  enrollmentNumber: string;
  linkExpiresAt: string | null;
  canSign: boolean;
  /** The secret of the signing link. Present only in the reply that made the link. */
  clientLinkToken: string | null;
  /** The proforma raised when the agreement was signed, for those who may see billing. */
  proforma: { id: string; number: string; status: ProformaStatus } | null;
  canCreateProforma: boolean;
};

/** What the client sees on the signing link. */
export type ClientAgreement = {
  number: string;
  status: AgreementStatus;
  terms: AgreementTerms;
  agreementDate: string;
  signedOn: string | null;
  signedByName: string | null;
};

// ---------- Proforma invoices, payments and bank accounts ----------

export type ProformaStatus = "Unpaid" | "PartPaid" | "Overdue" | "Paid";
export type PaymentMode = "Neft" | "Rtgs" | "Upi" | "Cheque" | "Wire";

export type BankAccount = {
  id: string;
  bankName: string;
  accountName: string;
  accountNumber: string;
  ifsc: string | null;
  swift: string | null;
  currency: Currency;
};

export type ProformaListItem = {
  id: string;
  number: string;
  companyId: string;
  companyName: string;
  facilityName: string;
  schemeName: string;
  issuedOn: string;
  dueOn: string;
  advancePercent: number;
  currency: Currency;
  /** The advance asked for. */
  amount: number;
  received: number;
  status: ProformaStatus;
  hasCreditException: boolean;
  invoiceId: string | null;
  invoiceNumber: string | null;
  /** The advance is in or a credit exception is approved, and no tax invoice exists yet. */
  readyToInvoice: boolean;
};

export type CreditException = {
  id: string;
  proformaId: string;
  proformaNumber: string;
  companyName: string;
  facilityName: string;
  currency: Currency;
  amount: number;
  reason: string;
  payBy: string;
  fileName: string | null;
  approvedBy: string | null;
  approvedOn: string;
  status: "Approved" | "Paid";
};

export type ProformaList = { items: ProformaListItem[]; creditExceptions: CreditException[]; canRecord: boolean; canApproveCredit: boolean };

export type Payment = {
  id: string;
  number: string;
  proformaId: string;
  proformaNumber: string;
  companyId: string;
  companyName: string;
  companyLegalName: string;
  facilityName: string;
  receivedOn: string;
  mode: PaymentMode;
  reference: string;
  bankAccount: string;
  currency: Currency;
  amount: number;
  adviceFileName: string | null;
  recordedBy: string | null;
};

export type PaymentList = { items: Payment[]; organisation: DocumentParties["organisation"]; canRecord: boolean };

export type Proforma = {
  summary: ProformaListItem;
  companyLegalName: string;
  document: DocumentParties;
  lines: (FeeLine & { amount: number })[];
  amounts: QuotationAmounts;
  discountPercent: number;
  payTo: BankAccount | null;
  /** What is still missing from the advance. */
  advanceDue: number;
  /** What is still missing from the whole fee. */
  outstanding: number;
  /** Why the audit may be scheduled, or null while it waits for the advance. */
  clearance: "AdvanceReceived" | "CreditException" | null;
  payments: Payment[];
  creditException: CreditException | null;
  links: { quotationId: string; quotationNumber: string; agreementId: string; agreementNumber: string };
  can: { editAdvance: boolean; recordPayment: boolean; approveCredit: boolean; createInvoice: boolean };
};

export type PayableProforma = {
  id: string;
  number: string;
  companyName: string;
  facilityName: string;
  currency: Currency;
  /** The advance still due, or the rest of the fee once the advance is in. */
  due: number;
  /** The most a payment can be. */
  outstanding: number;
  awaitingAdvance: boolean;
};

export type PaymentOptions = { proformas: PayableProforma[]; bankAccounts: BankAccount[]; modes: PaymentMode[]; today: string };

// ---------- Tax invoices and credit notes ----------

export type CreditNoteReason = "AuditCancelled" | "AuditRescheduled" | "LodgingOrTravelNotUsed" | "BillingError";

export type InvoiceListItem = {
  id: string;
  number: string;
  proformaId: string;
  proformaNumber: string;
  companyId: string;
  companyName: string;
  facilityName: string;
  schemeName: string;
  issuedOn: string;
  dueOn: string;
  taxTreatment: TaxTreatment;
  currency: Currency;
  taxAmount: number;
  total: number;
  /** What the client still owes after receipts and credit notes. */
  balance: number;
  status: ProformaStatus;
};

export type CreditNote = {
  id: string;
  number: string;
  invoiceId: string;
  invoiceNumber: string;
  companyName: string;
  issuedOn: string;
  reason: CreditNoteReason;
  notes: string | null;
  currency: Currency;
  amount: number;
  createdBy: string | null;
};

/** A proforma a tax invoice can be raised for. */
export type InvoiceCandidate = { proformaId: string; number: string; companyName: string; facilityName: string; currency: Currency; total: number };

export type InvoiceList = { items: InvoiceListItem[]; creditNotes: CreditNote[]; candidates: InvoiceCandidate[]; canCreate: boolean; canChange: boolean };

export type Invoice = {
  summary: InvoiceListItem;
  companyLegalName: string;
  document: DocumentParties;
  lines: (FeeLine & { amount: number })[];
  amounts: QuotationAmounts;
  discountPercent: number;
  /** The letter of undertaking, on an export invoice. */
  lutNumber: string | null;
  payTo: BankAccount | null;
  received: number;
  credited: number;
  /** What the client is owed back when receipts and credit notes exceed the invoice. */
  refundDue: number;
  irn: "NotApplicable" | "Pending" | "Registered";
  /** The most a further credit note can be. */
  creditLimit: number;
  payments: Payment[];
  creditNotes: CreditNote[];
  links: { proformaId: string; proformaNumber: string; quotationId: string; quotationNumber: string };
  can: { creditNote: boolean; recordPayment: boolean; registerIrn: boolean };
};

/** What one client still owes in one currency: not yet due, 1 to 30 days late, 31 to 60, 61 to 90, over 90. */
export type OutstandingRow = { companyId: string; companyName: string; currency: Currency; buckets: number[]; total: number };
