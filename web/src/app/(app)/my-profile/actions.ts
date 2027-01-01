"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { Auditor } from "@/lib/auditor-types";

export type ContactValues = { phone: string; baseCity: string; languages: string[] };
export type ConflictValues = { companyId: string; reason: string };

/** The auditor's new phone number, base city and languages. Offers show the distance from the base city. */
export async function saveMyContact(values: ContactValues): Promise<SaveResult> {
  const result = await authedApi<Auditor>("/auditors/me/contact", { method: "PUT", body: values });
  if (!result.ok) return toSaveFailure(result.problem);
  revalidatePath("/my-profile");
  revalidatePath("/my-offers");
  return { ok: true, message: "Details saved", data: undefined };
}

/** A conflict of interest the auditor declares. They are not offered audits for that company again. */
export async function declareConflict(values: ConflictValues): Promise<SaveResult> {
  const result = await authedApi<Auditor>("/auditors/me/conflicts", { method: "POST", body: { companyId: values.companyId || null, reason: values.reason } });
  if (!result.ok) return toSaveFailure(result.problem);
  revalidatePath("/my-profile");
  return { ok: true, message: "Conflict declared", data: undefined };
}
