"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { Payment, Proforma } from "@/lib/client-types";
import type { AdvanceValues } from "./billing-model";

function refresh(proformaId: string) {
  revalidatePath("/proformas");
  revalidatePath(`/proformas/${proformaId}`);
  revalidatePath("/payments");
  revalidatePath("/invoices", "layout");
  revalidatePath("/ageing");
  revalidatePath("/agreements", "layout");
}

const url = (id: string, rest: string) => `/proformas/${encodeURIComponent(id)}${rest}`;

/** Records money received. The form data holds proformaId, amount, receivedOn, mode, reference, bankAccountId and file. */
export async function recordPayment(data: FormData): Promise<SaveResult> {
  const result = await authedApi<Payment>("/payments", { method: "POST", body: data });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(result.data.proformaId);
  return { ok: true, message: `${result.data.number} recorded`, data: undefined };
}

/** Lets the audit be scheduled before the advance is paid. The form data holds payBy, reason and file. */
export async function approveCreditException(id: string, data: FormData): Promise<SaveResult> {
  const result = await authedApi<Proforma>(url(id, "/credit-exception"), { method: "POST", body: data });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(id);
  return { ok: true, message: `Credit exception approved for ${result.data.summary.number}. The audit can be scheduled.`, data: undefined };
}

export async function changeAdvance(id: string, values: AdvanceValues): Promise<SaveResult> {
  const result = await authedApi<Proforma>(url(id, "/advance"), {
    method: "PUT",
    body: { advancePercent: Number(values.advancePercent), dueOn: values.dueOn || null },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(id);
  return { ok: true, message: "Proforma saved", data: undefined };
}

/** Raises the proforma for a signed agreement that has none. Gives back its id. */
export async function createProforma(agreementId: string): Promise<SaveResult<string>> {
  const result = await authedApi<Proforma>(`/agreements/${encodeURIComponent(agreementId)}/proforma`, { method: "POST" });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(result.data.summary.id);
  revalidatePath(`/agreements/${agreementId}`);
  return { ok: true, message: `${result.data.summary.number} created`, data: result.data.summary.id };
}
