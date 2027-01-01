"use server";

import { revalidatePath } from "next/cache";
import type { RevealResult } from "@/components/data";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { AuditFirm, Auditor, OnboardingStep } from "@/lib/auditor-types";
import { auditorErrors, type LeaveValues } from "./auditor-model";

function refresh() {
  revalidatePath("/auditors", "layout");
  revalidatePath("/audit-firms");
}

const url = (id: string, rest = "") => `/auditors/${encodeURIComponent(id)}${rest}`;

/** Adds an auditor, or saves changes to one. The form data holds the payload and the files chosen. */
export async function saveAuditor(id: string | null, data: FormData): Promise<SaveResult<string>> {
  const result = await authedApi<Auditor>(id ? url(id) : "/auditors", { method: id ? "PUT" : "POST", body: data });
  if (!result.ok) {
    const failure = toSaveFailure(result.problem);
    return { ...failure, fieldErrors: result.problem.errors ? auditorErrors(result.problem.errors) : undefined };
  }
  refresh();
  const { fullName, status } = result.data;
  const message = status === "Onboarding" ? `${fullName} ${id ? "saved" : "added"}. Offers stay off until onboarding is complete.` : `${fullName} saved`;
  return { ok: true, message, data: result.data.id };
}

async function change(path: string, init: { method: "POST" | "PUT" | "DELETE"; body?: unknown }, message: (auditor: Auditor) => string): Promise<SaveResult> {
  const result = await authedApi<Auditor>(path, init);
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  return { ok: true, message: message(result.data), data: undefined };
}

export async function endEngagement(id: string, reason: string): Promise<SaveResult> {
  return change(url(id, "/end"), { method: "POST", body: { reason } }, () => "Engagement ended");
}

export async function completeStep(id: string, step: OnboardingStep): Promise<SaveResult> {
  return change(url(id, `/onboarding/${step}`), { method: "POST" }, (auditor) =>
    auditor.status === "Active" ? `${auditor.fullName} is active and can receive offers` : "Step completed",
  );
}

/** The form data holds schemeCode, registrationNumber, validFrom, validTo and, when one was chosen, the file. */
export async function saveQualification(id: string, qualificationId: string | null, data: FormData): Promise<SaveResult> {
  return change(
    url(id, qualificationId ? `/qualifications/${qualificationId}` : "/qualifications"),
    { method: qualificationId ? "PUT" : "POST", body: data },
    () => "Qualification saved",
  );
}

export async function removeQualification(id: string, qualificationId: string): Promise<SaveResult> {
  return change(url(id, `/qualifications/${qualificationId}`), { method: "DELETE" }, () => "Qualification removed");
}

export async function addDates(id: string, kind: "Leave" | "Available", values: LeaveValues): Promise<SaveResult> {
  return change(
    url(id, "/availability"),
    { method: "POST", body: { kind, label: kind === "Leave" ? values.label : null, from: values.from || null, to: values.to || null } },
    () => (kind === "Leave" ? "Leave added" : "Availability added"),
  );
}

export async function removeDates(id: string, periodId: string): Promise<SaveResult> {
  return change(url(id, `/availability/${periodId}`), { method: "DELETE" }, () => "Dates removed");
}

export async function revealAuditor(id: string, field: "phone" | "email" | "pan" | "account", reason: string): Promise<RevealResult> {
  const result = await authedApi<{ value: string }>(url(id, "/reveal"), { method: "POST", body: { field, reason } });
  return result.ok ? { ok: true, value: result.data.value } : { ok: false, message: result.problem.detail };
}

/** Adds an audit firm, or saves changes to one. The form data holds the fields and, when one was chosen, the signed contract. */
export async function saveFirm(id: string | null, data: FormData): Promise<SaveResult> {
  const result = await authedApi<AuditFirm>(id ? `/audit-firms/${encodeURIComponent(id)}` : "/audit-firms", { method: id ? "PUT" : "POST", body: data });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  return { ok: true, message: "Audit firm saved", data: undefined };
}
