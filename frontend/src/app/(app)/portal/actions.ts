"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { AuditPortal, PortalLine } from "@/lib/scheduling-types";
import type { ReferenceValues, StageValues, SubmissionValues } from "./portal-model";

/** The secret of a new link to the report, or null when none was made. */
type Token = string | null;

/** The portal record moves the audit on, so everything that shows the audit is read again. */
async function save(auditId: string, rest: string, method: "POST" | "PUT", body: unknown, message: string): Promise<SaveResult<Token>> {
  const result = await authedApi<AuditPortal>(`/portal/${encodeURIComponent(auditId)}${rest}`, { method, body });
  revalidatePath("/", "layout");
  if (!result.ok) return toSaveFailure(result.problem);
  return { ok: true, message, data: result.data.linkToken };
}

export async function saveReference(auditId: string, values: ReferenceValues): Promise<SaveResult<Token>> {
  return save(auditId, "/reference", "PUT", { reference: values.reference.trim(), link: values.link.trim() }, "Reference saved");
}

export async function updateStage(auditId: string, values: StageValues): Promise<SaveResult<Token>> {
  return save(auditId, "/stage", "POST", { stage: Number(values.stage), reachedOn: values.reachedOn }, "Stage updated");
}

export async function recordSubmission(auditId: string, values: SubmissionValues): Promise<SaveResult<Token>> {
  return save(auditId, "/submission", "POST", { submittedOn: values.submittedOn, note: values.note.trim() || null }, "Submission recorded");
}

/** The form data holds method, publishedOn and, for a secure link, the report as file. */
export async function releaseReport(auditId: string, data: FormData): Promise<SaveResult<Token>> {
  return save(auditId, "/release", "POST", data, "Report released");
}

export async function newReportLink(auditId: string): Promise<SaveResult<Token>> {
  return save(auditId, "/link", "POST", undefined, "New link made");
}

export async function remindAuditor(auditId: string): Promise<SaveResult> {
  const result = await authedApi<PortalLine>(`/portal/${encodeURIComponent(auditId)}/remind`, { method: "POST" });
  if (!result.ok) return toSaveFailure(result.problem);
  return { ok: true, message: `Reminder queued for ${result.data.auditorName}`, data: undefined };
}
