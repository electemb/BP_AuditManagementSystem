"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { Invoice } from "@/lib/client-types";
import type { CreditNoteValues } from "./invoice-model";

function refresh() {
  revalidatePath("/invoices", "layout");
  revalidatePath("/ageing");
  revalidatePath("/proformas", "layout");
  revalidatePath("/payments");
}

const url = (id: string, rest: string) => `/invoices/${encodeURIComponent(id)}${rest}`;

/** Raises the tax invoice for a proforma that is cleared for scheduling. Gives back the invoice id. */
export async function createInvoice(proformaId: string): Promise<SaveResult<string>> {
  const result = await authedApi<Invoice>("/invoices", { method: "POST", body: { proformaId } });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  return { ok: true, message: `${result.data.summary.number} created`, data: result.data.summary.id };
}

export async function issueCreditNote(id: string, values: CreditNoteValues): Promise<SaveResult> {
  const result = await authedApi<Invoice>(url(id, "/credit-notes"), {
    method: "POST",
    body: { amount: Number(values.amount), issuedOn: values.issuedOn || null, reason: values.reason, notes: values.notes.trim() || null },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  // The newest note has the highest number, whichever way the list is ordered.
  const note = [...result.data.creditNotes].sort((a, b) => b.number.localeCompare(a.number, undefined, { numeric: true }))[0];
  return { ok: true, message: note ? `${note.number} created` : "Credit note created", data: undefined };
}

/** Records that the invoice has been registered on the e-invoice portal. */
export async function markRegistered(id: string): Promise<SaveResult> {
  const result = await authedApi<Invoice>(url(id, "/irn"), { method: "POST" });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  return { ok: true, message: "Marked as registered", data: undefined };
}
