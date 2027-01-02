"use server";

import { revalidatePath } from "next/cache";
import type { ConsentLine } from "@/lib/admin-types";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";

export async function withdrawConsent(id: string, reason: string): Promise<SaveResult> {
  const result = await authedApi<ConsentLine>(`/consents/${encodeURIComponent(id)}/withdraw`, { method: "POST", body: { reason } });
  revalidatePath("/", "layout");
  return result.ok ? { ok: true, message: "Withdrawal recorded", data: undefined } : toSaveFailure(result.problem);
}

/** A private link for the person who gave this consent. The secret in it is shown once. */
export async function createConsentLink(id: string): Promise<SaveResult<string>> {
  const result = await authedApi<{ token: string }>(`/consents/${encodeURIComponent(id)}/link`, { method: "POST" });
  return result.ok ? { ok: true, message: "", data: result.data.token } : toSaveFailure(result.problem);
}
