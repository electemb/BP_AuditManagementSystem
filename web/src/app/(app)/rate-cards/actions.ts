"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { BusinessProfile, RateCard } from "@/lib/client-types";
import { bandErrors, profilePayload, ratePayload, type ProfileValues, type RateValues } from "./rate-model";

const url = (id: string, rest = "") => `/rate-cards/${encodeURIComponent(id)}${rest}`;

export async function saveRateCard(values: RateValues, id: string | null): Promise<SaveResult> {
  const result = await authedApi<RateCard>(id ? url(id) : "/rate-cards", { method: id ? "PUT" : "POST", body: ratePayload(values) });
  if (!result.ok) {
    const failure = toSaveFailure(result.problem);
    return { ...failure, fieldErrors: result.problem.errors ? bandErrors(result.problem.errors) : undefined };
  }
  revalidatePath("/rate-cards");
  return { ok: true, message: "Rate card saved", data: undefined };
}

export async function copyRateCard(id: string): Promise<SaveResult> {
  const result = await authedApi<RateCard>(url(id, "/copy"), { method: "POST" });
  if (!result.ok) return toSaveFailure(result.problem);
  revalidatePath("/rate-cards");
  return { ok: true, message: "Rate card copied", data: undefined };
}

export async function deleteRateCard(id: string): Promise<SaveResult> {
  const result = await authedApi<void>(url(id), { method: "DELETE" });
  if (!result.ok) return toSaveFailure(result.problem);
  revalidatePath("/rate-cards");
  return { ok: true, message: "Rate card deleted", data: undefined };
}

export async function saveBusinessProfile(values: ProfileValues): Promise<SaveResult> {
  const result = await authedApi<BusinessProfile>("/business-profile", { method: "PUT", body: profilePayload(values) });
  if (!result.ok) return toSaveFailure(result.problem);
  revalidatePath("/org-settings");
  revalidatePath("/quotations", "layout");
  return { ok: true, message: "Business details saved", data: undefined };
}
