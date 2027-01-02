import type { AuditDateView, AuditEventKind, AuditStatus } from "@/lib/scheduling-types";
import { dateValues, type DateSubject, type DateValues } from "../allocation/allocation-model";

/** Every stage an audit goes through, in order. */
export const STAGES = [
  "Awaiting payment",
  "Ready to schedule",
  "Scheduled",
  "In progress",
  "Fieldwork done",
  "Under review",
  "Submitted on portal",
  "Report released",
  "Findings open",
  "Closed",
];

export const EVENT_LABELS: Record<AuditEventKind, [label: string, icon: string]> = {
  ReadyToSchedule: ["Ready to schedule", "check"],
  Scheduled: ["Scheduled", "calendar-check"],
  Rescheduled: ["Rescheduled", "calendar-clock"],
  Reassigned: ["Auditor removed", "repeat"],
  InProgress: ["In progress", "map-pin"],
  FieldworkDone: ["Fieldwork done", "check"],
  UnderReview: ["Under review", "clipboard-check"],
  Returned: ["Returned", "rotate-ccw"],
  ReviewApproved: ["Review approved", "circle-check"],
  SubmittedOnPortal: ["Submitted on portal", "monitor-check"],
  ReportReleased: ["Report released", "file-check"],
  FindingsOpen: ["Findings open", "flag"],
  Closed: ["Closed", "circle-check"],
  Cancelled: ["Cancelled", "ban"],
};

export const BEFORE_VISIT: AuditStatus[] = ["ReadyToSchedule", "Scheduled"];
export const ON_SITE: AuditStatus[] = ["InProgress", "FieldworkDone", "UnderReview", "Returned"];
export const ON_PORTAL: AuditStatus[] = ["SubmittedOnPortal", "ReportReleased", "FindingsOpen"];

/** The date for sorting, search and export. A sealed day stays sealed in all three. */
export function dateValue(date: AuditDateView): string {
  if (!date.set) return "";
  return date.firstDay ?? (date.windowFrom ? `${date.windowFrom} to ${date.windowTo}` : "Sealed until check-in");
}

export type RescheduleValues = DateValues & { requestedBy: string; charge: string; reason: string };

export const rescheduleValues = (audit: DateSubject): RescheduleValues => ({ ...dateValues(audit), requestedBy: "", charge: "", reason: "" });

export type CancelValues = { requestedBy: string; charge: string; reason: string };

/** Who asked, what they are charged and why: asked for when an audit is moved and when it is cancelled. */
export function checkTerms(values: CancelValues): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.requestedBy) errors.requestedBy = "Choose one.";
  if (values.charge.trim() && !(/^\d+(\.\d{1,2})?$/.test(values.charge.trim()) && Number(values.charge) <= 10_000_000)) errors.charge = "Enter the amount in rupees.";
  if (values.reason.trim().length < 4) errors.reason = "Enter a reason.";
  return errors;
}
