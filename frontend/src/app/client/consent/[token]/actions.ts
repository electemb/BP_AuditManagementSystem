"use server";

import { revalidatePath } from "next/cache";
import type { ClientConsentPage } from "@/lib/admin-types";
import { api, toSaveFailure, type SaveResult } from "@/lib/api";
import { formatDate } from "@/lib/format";

const url = (token: string, path: string) => `/public/consent-links/${encodeURIComponent(token)}${path}`;

// The link's secret is what lets these through; there is no session.

export async function withdrawMyConsent(token: string, id: string): Promise<SaveResult> {
  const result = await api<ClientConsentPage>(url(token, `/consents/${encodeURIComponent(id)}/withdraw`), { method: "POST" });
  if (!result.ok) return toSaveFailure(result.problem);
  revalidatePath(`/client/consent/${token}`);
  return { ok: true, message: "Consent withdrawn", data: undefined };
}

export async function sendMyRequest(token: string, values: { type: string; details: string }): Promise<SaveResult> {
  const result = await api<{ number: string; dueOn: string }>(url(token, "/data-requests"), { method: "POST", body: values });
  if (!result.ok) return toSaveFailure(result.problem);
  return { ok: true, message: `We received your request. Its number is ${result.data.number}. We answer by ${formatDate(result.data.dueOn)}.`, data: undefined };
}
