import { addDays } from "@/lib/format";
import type { AuditFindings, FindingLine } from "@/lib/scheduling-types";

export const TITLE_MAX = 90;

export type FindingValues = { reference: string; severity: string; title: string; dueOn: string };

export const findingValues = (audit: AuditFindings, finding: FindingLine | null): FindingValues =>
  finding
    ? { reference: finding.reference, severity: finding.severity, title: finding.title, dueOn: finding.dueOn }
    : { reference: audit.nextReference, severity: "", title: "", dueOn: "" };

/** The due date that goes with a severity: its days, counted from the day the report was published. */
export function dueFor(audit: AuditFindings, severity: string): string | null {
  const days = audit.severities.find((known) => known.name === severity)?.days;
  return days === undefined ? null : addDays(audit.publishedOn ?? audit.today, days);
}

/** The severities to choose from. One that has left the scheme stays on the finding that has it. */
export function severityOptions(audit: AuditFindings, finding: FindingLine | null) {
  const options = audit.severities.map(({ name, days }) => ({ value: name, label: `${name}, ${days} days to fix` }));
  return finding && !audit.severities.some((known) => known.name === finding.severity) ? [{ value: finding.severity, label: finding.severity }, ...options] : options;
}

export function checkFinding(values: FindingValues, audit: AuditFindings): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.reference.trim()) errors.reference = "Enter the portal reference.";
  if (!values.severity) errors.severity = "Choose the severity.";
  if (!values.title.trim()) errors.title = "Enter a short title.";
  else if (values.title.trim().length > TITLE_MAX) errors.title = `Keep the title to ${TITLE_MAX} characters.`;
  if (!values.dueOn) errors.dueOn = "Choose the due date.";
  else if (audit.publishedOn && values.dueOn < audit.publishedOn) errors.dueOn = "The due date cannot be before the report was published.";
  return errors;
}

export const findingState = (finding: { status: string; overdue: boolean }) => (finding.overdue ? "Overdue" : finding.status);
