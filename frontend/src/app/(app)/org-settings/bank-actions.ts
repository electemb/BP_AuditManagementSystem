"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { BankAccount } from "@/lib/client-types";
import type { BankValues } from "./bank-accounts";

function refresh() {
  revalidatePath("/org-settings");
  revalidatePath("/proformas", "layout");
  revalidatePath("/payments");
}

export async function saveBankAccount(values: BankValues, id: string | null): Promise<SaveResult> {
  const result = await authedApi<BankAccount>(id ? `/bank-accounts/${encodeURIComponent(id)}` : "/bank-accounts", {
    method: id ? "PUT" : "POST",
    body: {
      bankName: values.bankName.trim(),
      accountName: values.accountName.trim(),
      accountNumber: values.accountNumber.trim(),
      ifsc: values.ifsc.trim() || null,
      swift: values.swift.trim() || null,
      currency: values.currency,
    },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  return { ok: true, message: "Bank account saved", data: undefined };
}

export async function deleteBankAccount(id: string): Promise<SaveResult> {
  const result = await authedApi<void>(`/bank-accounts/${encodeURIComponent(id)}`, { method: "DELETE" });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  return { ok: true, message: "Bank account deleted", data: undefined };
}
