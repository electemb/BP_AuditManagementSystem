"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { Enrollment, EnrollmentLink } from "@/lib/client-types";
import { applicationErrors } from "./application-model";

function refresh(enrollment?: Enrollment) {
  revalidatePath("/enrollments");
  revalidatePath("/companies");
  revalidatePath("/facilities");
  revalidatePath("/leads");
  revalidatePath("/follow-ups");
  if (enrollment) {
    revalidatePath(`/enrollments/${enrollment.summary.id}`);
    revalidatePath(`/companies/${enrollment.summary.companyId}`);
  }
}

/** Saves a whole application. The form data holds the details as JSON and one part per attached file. */
export async function createEnrollment(data: FormData): Promise<SaveResult<string>> {
  const result = await authedApi<Enrollment>("/enrollments", { method: "POST", body: data });
  if (!result.ok) {
    const failure = toSaveFailure(result.problem);
    return { ...failure, fieldErrors: result.problem.errors ? applicationErrors(result.problem.errors) : undefined };
  }
  refresh(result.data);
  return { ok: true, message: `${result.data.summary.number} submitted`, data: result.data.summary.id };
}

export type EnrollmentEdit = { facilityId: string; schemeCode: string; payingCompanyId: string; ownerId: string; source: string; scopeNotes: string };

export async function updateEnrollment(id: string, input: EnrollmentEdit): Promise<SaveResult> {
  const result = await authedApi<Enrollment>(`/enrollments/${encodeURIComponent(id)}`, {
    method: "PUT",
    body: { ...input, ownerId: input.ownerId || null, scopeNotes: input.scopeNotes.trim() || null },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(result.data);
  return { ok: true, message: "Enrollment saved", data: undefined };
}

async function move(id: string, step: "submit" | "hold" | "resume", done: (number: string) => string, reason?: string): Promise<SaveResult> {
  const result = await authedApi<Enrollment>(`/enrollments/${encodeURIComponent(id)}/${step}`, {
    method: "POST",
    body: reason === undefined ? undefined : { reason },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(result.data);
  return { ok: true, message: done(result.data.summary.number), data: undefined };
}

export async function submitEnrollment(id: string): Promise<SaveResult> {
  return move(id, "submit", (number) => `${number} submitted`);
}

export async function holdEnrollment(id: string, reason: string): Promise<SaveResult> {
  return move(id, "hold", (number) => `${number} is on hold`, reason);
}

export async function resumeEnrollment(id: string): Promise<SaveResult> {
  return move(id, "resume", (number) => `${number} resumed`);
}

export async function deleteEnrollment(id: string): Promise<SaveResult> {
  const result = await authedApi<void>(`/enrollments/${encodeURIComponent(id)}`, { method: "DELETE" });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  return { ok: true, message: "Enrollment deleted", data: undefined };
}

export type LinkInput = { contactName: string; email: string; schemeCode: string; expiresInDays: string };

export async function createEnrollmentLink(input: LinkInput): Promise<SaveResult<EnrollmentLink>> {
  const result = await authedApi<EnrollmentLink>("/enrollment-links", {
    method: "POST",
    body: { ...input, expiresInDays: Number(input.expiresInDays) },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  return { ok: true, message: `Enrollment link ready for ${result.data.contactName}`, data: result.data };
}
