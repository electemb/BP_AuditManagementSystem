"use server";

import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";

/** Reads the whole log and checks that every entry still fits the one before it. */
export async function checkLog(): Promise<SaveResult<{ brokenAt: number | null }>> {
  const result = await authedApi<{ entries: number; brokenAt: number | null }>("/audit-log/check");
  if (!result.ok) return toSaveFailure(result.problem);
  const { entries, brokenAt } = result.data;
  const message =
    brokenAt === null
      ? `All ${entries.toLocaleString("en-IN")} entries are in order. Nothing was altered or removed.`
      : `Entry ${brokenAt} does not fit the one before it. It was altered, or an entry before it was removed.`;
  return { ok: true, message, data: { brokenAt } };
}
