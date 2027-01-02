import type { Consent, ConsentPurpose } from "./client-types";

// What the API sends for the administration screens: consents, data requests, retention, templates and the audit log.

export type ConsentLine = {
  id: string;
  subjectName: string;
  companyId: string;
  companyName: string;
  purpose: ConsentPurpose;
  noticeVersion: string;
  channel: string;
  ipAddress: string | null;
  grantedAt: string;
  withdrawnAt: string | null;
  withdrawalNote: string | null;
};

export type ClientConsentPage = { subjectName: string; companyName: string; consents: Consent[] };

export type DataRequestType = "Access" | "Correction" | "Deletion";

export type DataRequest = {
  id: string;
  number: string;
  type: DataRequestType;
  personName: string;
  companyId: string;
  companyName: string;
  receivedOn: string;
  dueOn: string;
  identityChecked: boolean;
  details: string;
  status: "InProgress" | "Completed";
  completedOn: string | null;
  outcome: string | null;
  completedByName: string | null;
  /** The person asked through their own link, so nobody has checked who they are yet. */
  fromClientLink: boolean;
};

export type DataRequestList = { items: DataRequest[]; companies: { id: string; name: string }[]; today: string };

export type PersonalDataExport = { number: string; personName: string; items: { record: string; field: string; value: string }[] };

export type RetentionPolicy = {
  id: string;
  kind: string;
  keepFor: number;
  unit: "Months" | "Years";
  action: "Delete" | "Anonymise";
  actions: ("Delete" | "Anonymise")[];
  lastRunOn: string | null;
  lastRemoved: number | null;
};

export type RetentionList = { items: RetentionPolicy[]; jobEnabled: boolean };

export type MessageTemplate = {
  id: string;
  eventName: string;
  sentTo: string;
  dateRule: "Internal" | "NoDate" | "AnnouncedOnly" | "WindowOnly";
  channels: string[];
  subject: string;
  body: string;
  enabled: boolean;
  fields: string[];
  updatedAt: string | null;
};

export type MessageTemplateList = { items: MessageTemplate[]; channels: string[]; canManage: boolean };

export type AuditLogEntry = {
  id: string;
  /** The place in the chained log. Null for a sign-in, which is kept in a list of its own. */
  number: number | null;
  occurredAt: string;
  person: string;
  role: string | null;
  action: string;
  entityType: string;
  entityName: string;
  detail: string | null;
  reason: string | null;
  ipAddress: string | null;
};

export type AuditLog = { items: AuditLogEntry[]; from: string; to: string; truncated: boolean };
