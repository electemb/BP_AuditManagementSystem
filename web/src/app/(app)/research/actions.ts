"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { ResearchFile } from "@/lib/client-types";
import type { DecisionInput } from "./research-model";

/** A research step changes the enrollment and the client's risk rating too. */
function refresh(file: ResearchFile) {
  revalidatePath("/research");
  revalidatePath(`/research/${file.summary.id}`);
  revalidatePath("/enrollments");
  revalidatePath(`/enrollments/${file.summary.enrollmentId}`);
  revalidatePath("/companies");
  revalidatePath(`/companies/${file.summary.companyId}`);
}

const fileUrl = (id: string, rest = "") => `/research/${encodeURIComponent(id)}${rest}`;

/** Starts the research on a submitted enrollment. Gives back the id of the new research file. */
export async function startResearch(enrollmentId: string): Promise<SaveResult<string>> {
  const result = await authedApi<ResearchFile>(`/enrollments/${encodeURIComponent(enrollmentId)}/research`, { method: "POST" });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(result.data);
  return { ok: true, message: "Research started", data: result.data.summary.id };
}

/** Records one check. The form data holds source, checkedOn, severity, finding and an optional file. */
export async function recordCheck(id: string, category: string, data: FormData): Promise<SaveResult> {
  const result = await authedApi<ResearchFile>(fileUrl(id, `/checks/${encodeURIComponent(category)}`), { method: "PUT", body: data });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(result.data);
  return { ok: true, message: "Check saved", data: undefined };
}

export async function decideResearch(id: string, input: DecisionInput): Promise<SaveResult> {
  const result = await authedApi<ResearchFile>(fileUrl(id, "/decision"), {
    method: "POST",
    body: { decision: input.decision, conditions: input.conditions.trim() || null, reason: input.reason.trim() || null },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(result.data);
  const status = result.data.summary.status;
  const message =
    status === "AwaitingApproval" ? "Sent to the Reviewer for approval" : status === "NoGo" ? "Enrollment closed" : "Decision recorded. Sales can quote.";
  return { ok: true, message, data: undefined };
}

export async function returnResearch(id: string, reason: string): Promise<SaveResult> {
  const result = await authedApi<ResearchFile>(fileUrl(id, "/return"), { method: "POST", body: { reason } });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(result.data);
  return { ok: true, message: "Returned to Operations", data: undefined };
}
