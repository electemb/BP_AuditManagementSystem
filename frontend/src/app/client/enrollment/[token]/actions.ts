"use server";

import { api, toSaveFailure, type SaveResult } from "@/lib/api";
import { clientErrors } from "./client-model";

/** Sends the client's application. The link's secret is what lets it through; there is no session. */
export async function submitClientEnrollment(token: string, data: FormData): Promise<SaveResult<string>> {
  const result = await api<{ number: string }>(`/public/enrollment-links/${encodeURIComponent(token)}`, { method: "POST", body: data });
  if (!result.ok) {
    const failure = toSaveFailure(result.problem);
    return { ...failure, fieldErrors: result.problem.errors ? clientErrors(result.problem.errors) : undefined };
  }
  return { ok: true, message: "Application sent", data: result.data.number };
}
