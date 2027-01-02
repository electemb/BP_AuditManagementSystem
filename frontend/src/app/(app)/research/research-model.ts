import type { ResearchDecision, ResearchFile, ResearchStatus } from "@/lib/client-types";

// The words the research screens use, and what a person may do next on a research file.

export const DECISION_LABELS: Record<ResearchDecision, string> = { Go: "Go", GoWithConditions: "Go with conditions", NoGo: "No-go" };

/** The status of a research file. The list calls unfinished research Pending; the file itself calls it In progress. */
export function statusLabel(status: ResearchStatus, open: string): string {
  return status === "Open" ? open : status === "AwaitingApproval" ? "Awaiting approval" : DECISION_LABELS[status];
}

export const CHECK_FILE_HELP = "PDF, JPG or PNG, up to 10 MB";
export const CHECK_FILE_MAX_BYTES = 10 * 1024 * 1024;

export type CheckInput = { source: string; checkedOn: string; severity: string; finding: string; file: File | null };

export function checkCheck(values: CheckInput, today: string): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.source.trim()) errors.source = "Enter the source: a web address or a document name.";
  if (!values.checkedOn) errors.checkedOn = "Enter the date checked.";
  else if (values.checkedOn > today) errors.checkedOn = "The date checked cannot be in the future.";
  if (!values.severity) errors.severity = "Choose a severity.";
  if (!values.finding.trim()) errors.finding = "Say what you found. Write Nothing found if that is the case.";
  if (values.file && (values.file.size === 0 || values.file.size > CHECK_FILE_MAX_BYTES)) errors.file = "The file must be 10 MB or smaller, and not empty.";
  return errors;
}

export function checkFormData(values: CheckInput): FormData {
  const data = new FormData();
  data.set("source", values.source.trim());
  data.set("checkedOn", values.checkedOn);
  data.set("severity", values.severity);
  data.set("finding", values.finding.trim());
  if (values.file) data.set("file", values.file);
  return data;
}

export type DecisionInput = { decision: string; conditions: string; reason: string };

export function checkDecision(values: DecisionInput): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.decision) errors.decision = "Choose Go, Go with conditions or No-go.";
  if (values.decision === "GoWithConditions" && !values.conditions.trim()) errors.conditions = "Enter the conditions.";
  if (values.decision === "NoGo" && !values.reason.trim()) errors.reason = "Enter the reason.";
  return errors;
}

/** What the decision button does: Operations records or sends to the Reviewer, the Reviewer approves. */
export function decisionVerb(file: ResearchFile): string {
  return file.canApprove ? "Approve decision" : file.summary.risk === "High" ? "Send to Reviewer" : "Record decision";
}

/** Only web addresses become links, so a source can never run a script. */
export const isWebAddress = (source: string) => /^https?:\/\//i.test(source);
