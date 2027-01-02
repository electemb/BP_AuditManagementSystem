"use server";

import { revalidatePath } from "next/cache";
import type { MessageTemplate } from "@/lib/admin-types";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";

export type TemplateValues = { channels: string[]; subject: string; body: string; enabled: boolean };

const url = (id: string, path = "") => `/message-templates/${encodeURIComponent(id)}${path}`;

export async function saveTemplate(id: string, values: TemplateValues): Promise<SaveResult> {
  const result = await authedApi<MessageTemplate>(url(id), { method: "PUT", body: values });
  revalidatePath("/templates");
  return result.ok ? { ok: true, message: "Template saved", data: undefined } : toSaveFailure(result.problem);
}

export async function switchTemplate(id: string, enabled: boolean): Promise<SaveResult> {
  const result = await authedApi<MessageTemplate>(url(id, "/enabled"), { method: "PUT", body: { enabled } });
  revalidatePath("/templates");
  return result.ok ? { ok: true, message: `${result.data.eventName} is ${enabled ? "on" : "off"}`, data: undefined } : toSaveFailure(result.problem);
}
