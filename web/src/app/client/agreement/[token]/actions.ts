"use server";

import { revalidatePath } from "next/cache";
import { api, toSaveFailure, type SaveResult } from "@/lib/api";
import type { ClientAgreement } from "@/lib/client-types";

/** Signs the agreement for the client. The link's secret is what lets it through; there is no session. */
export async function signAgreement(token: string, fullName: string, hasAuthority: boolean): Promise<SaveResult> {
  const result = await api<ClientAgreement>(`/public/agreement-links/${encodeURIComponent(token)}`, {
    method: "POST",
    body: { fullName, hasAuthority },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  revalidatePath(`/client/agreement/${token}`);
  return { ok: true, message: "Agreement signed", data: undefined };
}
