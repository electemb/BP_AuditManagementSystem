"use server";

import { revalidatePath } from "next/cache";
import type { RetentionPolicy } from "@/lib/admin-types";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";

export type RetentionValues = { keepFor: string; unit: string; action: string };

export async function savePeriod(id: string, values: RetentionValues): Promise<SaveResult> {
  const result = await authedApi<RetentionPolicy>(`/retention/${encodeURIComponent(id)}`, { method: "PUT", body: { ...values, keepFor: Number(values.keepFor) } });
  revalidatePath("/retention");
  return result.ok ? { ok: true, message: "Retention period saved", data: undefined } : toSaveFailure(result.problem);
}
