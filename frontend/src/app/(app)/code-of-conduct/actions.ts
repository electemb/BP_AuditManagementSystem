"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { Conduct } from "@/lib/auditor-types";
import { plural } from "@/lib/format";

function refresh() {
  revalidatePath("/code-of-conduct");
  revalidatePath("/auditors", "layout");
  revalidatePath("/allocation", "layout");
}

const lowerFirst = (text: string) => text.charAt(0).toLowerCase() + text.slice(1);

/** Turns Sections[0].Heading into sections.0.heading, so each message lands on its box. */
function fieldErrors(errors: Record<string, string[]> | undefined): Record<string, string[]> | undefined {
  if (!errors) return undefined;
  return Object.fromEntries(
    Object.entries(errors).map(([name, messages]) => {
      const row = /^Sections\[(\d+)\]\.(.+)$/.exec(name);
      return [row ? `sections.${row[1]}.${lowerFirst(row[2])}` : lowerFirst(name), messages];
    }),
  );
}

export async function publishConduct(version: string, sections: { heading: string; text: string }[]): Promise<SaveResult> {
  const result = await authedApi<Conduct>("/code-of-conduct", { method: "POST", body: { version: version.trim(), sections } });
  if (!result.ok) return { ...toSaveFailure(result.problem), fieldErrors: fieldErrors(result.problem.errors) };
  refresh();
  return { ok: true, message: `Version ${result.data.version} published`, data: undefined };
}

export async function remindPending(): Promise<SaveResult> {
  const result = await authedApi<{ auditors: number }>("/code-of-conduct/remind", { method: "POST" });
  if (!result.ok) return toSaveFailure(result.problem);
  return { ok: true, message: `Reminder queued for ${plural(result.data.auditors, "auditor")}`, data: undefined };
}

export async function acceptConduct(fullName: string, agreed: boolean): Promise<SaveResult> {
  const result = await authedApi<Conduct>("/code-of-conduct/accept", { method: "POST", body: { fullName: fullName.trim(), agreed } });
  if (!result.ok) return { ...toSaveFailure(result.problem), fieldErrors: fieldErrors(result.problem.errors) };
  refresh();
  return { ok: true, message: "Code of conduct accepted", data: undefined };
}
