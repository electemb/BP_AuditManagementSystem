"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { Agreement, Quotation } from "@/lib/client-types";
import { quotationErrors, quotationPayload, type QuotationValues, type SendValues } from "./quotation-model";

/** A quotation shows on its enrollment and, once accepted, in the agreements. */
function refresh(quotation: { id: string; enrollmentId: string }) {
  revalidatePath("/quotations");
  revalidatePath(`/quotations/${quotation.id}`);
  revalidatePath("/agreements");
  revalidatePath("/enrollments");
  revalidatePath(`/enrollments/${quotation.enrollmentId}`);
}

const url = (id: string, rest = "") => `/quotations/${encodeURIComponent(id)}${rest}`;

/** Creates a draft, changes a draft, or makes the next revision. Gives back the quotation's id. */
export async function saveQuotation(values: QuotationValues, id: string | null, revision: boolean): Promise<SaveResult<string>> {
  const result = await authedApi<Quotation>(id ? url(id, revision ? "/revisions" : "") : "/quotations", {
    method: id && !revision ? "PUT" : "POST",
    body: quotationPayload(values),
  });
  if (!result.ok) {
    const failure = toSaveFailure(result.problem);
    return { ...failure, fieldErrors: result.problem.errors ? quotationErrors(result.problem.errors) : undefined };
  }
  const saved = result.data;
  refresh(saved.summary);
  return {
    ok: true,
    message: `${saved.summary.number} saved${saved.discountApproval === "Needed" ? ". An Admin must approve the discount." : ""}`,
    data: saved.summary.id,
  };
}

async function move(id: string, rest: string, body: unknown, message: (quotation: Quotation) => string): Promise<SaveResult> {
  const result = await authedApi<Quotation>(url(id, rest), { method: "POST", body });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(result.data.summary);
  return { ok: true, message: message(result.data), data: undefined };
}

export async function sendQuotation(id: string, contactIds: string[], values: SendValues): Promise<SaveResult> {
  const result = await move(id, "/send", { contactIds, channel: values.channel, message: values.message.trim() || null }, (q) => `${q.summary.number} marked as sent`);
  // The server names the field ContactIds; the form calls it contacts.
  return result.ok || !result.fieldErrors?.contactIds ? result : { ...result, fieldErrors: { ...result.fieldErrors, contacts: result.fieldErrors.contactIds } };
}

export async function approveDiscount(id: string): Promise<SaveResult> {
  return move(id, "/discount-approval", undefined, () => "Discount approved");
}

export async function rejectQuotation(id: string, reason: string): Promise<SaveResult> {
  return move(id, "/rejection", { reason }, (q) => `${q.summary.number} marked as rejected`);
}

export async function deleteQuotation(id: string, enrollmentId: string, number: string): Promise<SaveResult> {
  const result = await authedApi<void>(url(id), { method: "DELETE" });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh({ id, enrollmentId });
  return { ok: true, message: `${number} deleted`, data: undefined };
}

/**
 * The client accepted. The form data holds method, signatoryName, date, advancePercent and,
 * for a signed copy, the file. Gives back the agreement with the signing link's secret when
 * the client signs online.
 */
export async function acceptQuotation(id: string, enrollmentId: string, data: FormData): Promise<SaveResult<{ id: string; number: string; token: string | null }>> {
  const result = await authedApi<Agreement>(url(id, "/agreement"), { method: "POST", body: data });
  if (!result.ok) return toSaveFailure(result.problem);
  const agreement = result.data;
  refresh({ id, enrollmentId });
  revalidatePath(`/agreements/${agreement.summary.id}`);
  return {
    ok: true,
    message: agreement.summary.status === "Signed" ? `${agreement.summary.number} is signed and locked` : `${agreement.summary.number} is ready for the client to sign`,
    data: { id: agreement.summary.id, number: agreement.summary.number, token: agreement.clientLinkToken },
  };
}
