"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { Agreement } from "@/lib/client-types";

function refresh(agreement: Agreement) {
  revalidatePath("/agreements");
  revalidatePath(`/agreements/${agreement.summary.id}`);
  revalidatePath("/quotations");
  revalidatePath(`/quotations/${agreement.summary.quotationId}`);
  revalidatePath(`/enrollments/${agreement.enrollmentId}`);
}

const url = (id: string, rest: string) => `/agreements/${encodeURIComponent(id)}${rest}`;

/** Makes a new signing link, which replaces any link sent earlier. Gives back its secret. */
export async function issueAgreementLink(id: string): Promise<SaveResult<string>> {
  const result = await authedApi<Agreement>(url(id, "/link"), { method: "POST" });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(result.data);
  return { ok: true, message: "New signing link made", data: result.data.clientLinkToken ?? "" };
}

/** Records the client's signature from the signed copy. The form data holds date and file. */
export async function recordSignature(id: string, data: FormData): Promise<SaveResult> {
  const result = await authedApi<Agreement>(url(id, "/signature"), { method: "POST", body: data });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(result.data);
  return { ok: true, message: `${result.data.summary.number} is signed and locked`, data: undefined };
}
