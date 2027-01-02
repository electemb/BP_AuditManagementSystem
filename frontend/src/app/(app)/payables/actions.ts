"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import { plural } from "@/lib/format";
import type { Auditor } from "@/lib/auditor-types";
import type { PayableDetail } from "@/lib/scheduling-types";
import type { PayoutValues } from "./payable-model";

const url = (id: string, path = "") => `/payables/${encodeURIComponent(id)}${path}`;

/** The bank account the money goes to, masked. Null when the reader may not see it or there is none. */
export type PayeeBank = { accountNumber: string; ifsc: string; canReveal: boolean } | null;

export async function loadPayable(id: string): Promise<SaveResult<{ detail: PayableDetail; bank: PayeeBank }>> {
  const detail = await authedApi<PayableDetail>(url(id));
  if (!detail.ok) return toSaveFailure(detail.problem);
  const auditor = detail.data.can.pay ? await authedApi<Auditor>(`/auditors/${encodeURIComponent(detail.data.payable.auditorId)}`) : null;
  const bank = auditor?.ok && auditor.data.bank ? { accountNumber: auditor.data.bank.accountNumber, ifsc: auditor.data.bank.ifsc, canReveal: auditor.data.can.revealAccount } : null;
  return { ok: true, message: "", data: { detail: detail.data, bank } };
}

export async function approvePayable(id: string): Promise<SaveResult> {
  const result = await authedApi<PayableDetail>(url(id, "/approve"), { method: "POST" });
  revalidatePath("/", "layout");
  if (!result.ok) return toSaveFailure(result.problem);
  const paid = result.data.payable.status === "Paid";
  return { ok: true, message: paid ? "Payable approved. Nothing was owed." : "Payable approved. Finance can pay it.", data: undefined };
}

export async function approvePayables(ids: string[]): Promise<SaveResult> {
  const result = await authedApi<{ approved: number; waiting: number }>("/payables/approve", { method: "POST", body: { ids } });
  revalidatePath("/", "layout");
  if (!result.ok) return toSaveFailure(result.problem);
  const { approved, waiting } = result.data;
  const held = waiting ? ` ${plural(waiting, "payable")} left, because an expense is not decided yet.` : "";
  return { ok: true, message: `${plural(approved, "payable")} approved.${held}`, data: undefined };
}

export async function recordPayout(id: string, values: PayoutValues): Promise<SaveResult> {
  const result = await authedApi<PayableDetail>(url(id, "/payment"), {
    method: "POST",
    body: { taxDeducted: Number(values.taxDeducted || 0), paidOn: values.paidOn || null, mode: values.mode, reference: values.reference.trim() },
  });
  revalidatePath("/", "layout");
  return result.ok ? { ok: true, message: "Payment recorded", data: undefined } : toSaveFailure(result.problem);
}
