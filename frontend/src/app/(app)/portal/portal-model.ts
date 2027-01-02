import type { AuditPortal, PortalLine, ReleaseMethod } from "@/lib/scheduling-types";

/** What the dialogs need to know of a portal record, from the list or from the page of the audit. */
export type PortalSubject = {
  auditId: string;
  portalName: string;
  portalUrl: string;
  reference: string | null;
  link: string | null;
  stages: string[];
  stage: number | null;
  today: string;
};

export const subjectOf = (audit: AuditPortal): PortalSubject => ({ ...audit, stages: audit.stages.map((stage) => stage.name) });

export const subjectOfLine = (line: PortalLine, today: string): PortalSubject => ({ ...line, today });

export const canMove = (audit: Pick<PortalSubject, "stage" | "stages">) => audit.stage !== null && audit.stage < audit.stages.length - 1;

export const reportLink = (token: string) => `${window.location.origin}/client/report/${token}`;

export type ReferenceValues = { reference: string; link: string };

/** The form starts at the address of the portal, so only the rest has to be pasted. */
export const referenceValues = (audit: PortalSubject): ReferenceValues => ({
  reference: audit.reference ?? "",
  link: audit.link ?? (audit.portalUrl ? `${audit.portalUrl}/` : ""),
});

export function checkReference(values: ReferenceValues): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.reference.trim()) errors.reference = "Enter the reference.";
  if (!/^https?:\/\/\S+$/i.test(values.link.trim())) errors.link = "Enter a web address that starts with https://.";
  return errors;
}

/** A day that has been, and not before the one given. */
function checkDay(day: string, today: string, from: string | null, tooEarly: string): string | null {
  if (!day) return "Choose the date.";
  if (day > today) return "The date cannot be in the future.";
  return from && day < from ? tooEarly : null;
}

export type StageValues = { stage: string; reachedOn: string };

export function checkStage(values: StageValues, today: string): Record<string, string> {
  const reachedOn = checkDay(values.reachedOn, today, null, "");
  return { ...(values.stage ? {} : { stage: "Choose the stage." }), ...(reachedOn ? { reachedOn } : {}) } as Record<string, string>;
}

export type SubmissionValues = { submittedOn: string; note: string };

export function checkSubmission(values: SubmissionValues, audit: AuditPortal): Record<string, string> {
  const submittedOn = checkDay(values.submittedOn, audit.today, audit.firstDay, "The submission cannot be before the audit started.");
  return submittedOn ? { submittedOn } : {};
}

export type ReleaseValues = { method: ReleaseMethod; publishedOn: string; file: File | null };

export function checkRelease(values: ReleaseValues, audit: AuditPortal): Record<string, string> {
  const publishedOn = checkDay(values.publishedOn, audit.today, audit.submittedOn, "The report cannot be published before the submission.");
  return {
    ...(publishedOn ? { publishedOn } : {}),
    ...(values.method === "SecureLink" && !values.file ? { file: "Add the report." } : {}),
  } as Record<string, string>;
}
