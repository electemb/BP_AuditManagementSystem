"use server";

import { revalidatePath } from "next/cache";
import type { DataRequest, PersonalDataExport } from "@/lib/admin-types";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import { formatDate } from "@/lib/format";

export type RequestValues = { type: string; personName: string; companyId: string; receivedOn: string; identityChecked: boolean; details: string };
export type CompleteValues = { outcome: string; identityChecked: boolean };

export async function recordRequest(values: RequestValues): Promise<SaveResult> {
  const result = await authedApi<DataRequest>("/data-requests", {
    method: "POST",
    body: { ...values, companyId: values.companyId || null, receivedOn: values.receivedOn || null },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  revalidatePath("/", "layout");
  return { ok: true, message: `${result.data.number} recorded, due ${formatDate(result.data.dueOn)}`, data: undefined };
}

export async function completeRequest(id: string, values: CompleteValues): Promise<SaveResult> {
  const result = await authedApi<DataRequest>(`/data-requests/${encodeURIComponent(id)}/complete`, { method: "POST", body: values });
  revalidatePath("/", "layout");
  return result.ok ? { ok: true, message: `${result.data.number} completed`, data: undefined } : toSaveFailure(result.problem);
}

/** Everything held about the person, for the copy they asked for. Each export is written to the audit log. */
export async function exportPersonalData(id: string): Promise<SaveResult<PersonalDataExport>> {
  const result = await authedApi<PersonalDataExport>(`/data-requests/${encodeURIComponent(id)}/export`, { method: "POST" });
  return result.ok ? { ok: true, message: "Personal data exported. The export is in the audit log.", data: result.data } : toSaveFailure(result.problem);
}
