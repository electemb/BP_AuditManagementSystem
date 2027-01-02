"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { AuditReview } from "@/lib/scheduling-types";

/** A review moves the audit on, so everything that shows the audit is read again. */
async function save(auditId: string, rest: string, body: unknown, message: (data: AuditReview) => string): Promise<SaveResult> {
  const result = await authedApi<AuditReview>(`/reviews/${encodeURIComponent(auditId)}${rest}`, { method: "POST", body });
  revalidatePath("/", "layout");
  if (!result.ok) return toSaveFailure(result.problem);
  return { ok: true, message: message(result.data), data: undefined };
}

/** The form data holds reviewerId, note and the draft report as file. */
export async function sendForReview(auditId: string, data: FormData): Promise<SaveResult> {
  return save(auditId, "/send", data, (sent) => `Sent to ${sent.review?.reviewerName ?? "the Reviewer"}`);
}

export async function approveReview(auditId: string, checks: number[], comments: string): Promise<SaveResult> {
  return save(auditId, "/approve", { checks, comments: comments.trim() || null }, () => "Review approved");
}

export async function returnReview(auditId: string, reason: string): Promise<SaveResult> {
  return save(auditId, "/return", { reason }, () => "Returned to the auditor");
}
