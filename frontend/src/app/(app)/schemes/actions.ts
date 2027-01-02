"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { Scheme } from "@/lib/scheduling-types";
import type { SchemeValues } from "./scheme-model";

/** Adds a scheme, or changes the one given. Forms everywhere offer the schemes, so every page is read again. */
export async function saveScheme(id: string | null, values: SchemeValues): Promise<SaveResult> {
  const result = await authedApi<Scheme>(id ? `/schemes/${encodeURIComponent(id)}` : "/schemes", {
    method: id ? "PUT" : "POST",
    body: {
      ...values,
      lateAfterDays: Number(values.lateAfterDays),
      severities: values.severities.map(({ name, days }) => ({ name, days: Number(days) })),
      stages: values.stages.map(({ name }) => name),
    },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  revalidatePath("/", "layout");
  return { ok: true, message: `${result.data.name} saved`, data: undefined };
}
