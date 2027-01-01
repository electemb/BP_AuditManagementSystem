"use server";

import { revalidatePath, updateTag } from "next/cache";
import { BRANDING_TAG } from "@/lib/branding";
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

/** Saves the details, then the logo when one was chosen. The logo travels as form data under "file". */
export async function saveBusinessProfile(values: Omit<ProfileValues, "logo">, logo: FormData | null): Promise<SaveResult> {
  const result = await authedApi<BusinessProfile>("/business-profile", { method: "PUT", body: profilePayload(values) });
  if (!result.ok) return toSaveFailure(result.problem);
  const uploaded = logo ? await authedApi<BusinessProfile>("/business-profile/logo", { method: "POST", body: logo }) : null;
  // The name and logo are on every page, so the whole application is refreshed.
  updateTag(BRANDING_TAG);
  revalidatePath("/", "layout");
  if (uploaded && !uploaded.ok) {
    const failure = toSaveFailure(uploaded.problem);
    return { ...failure, error: `The details were saved, but the logo was not. ${failure.error}`, fieldErrors: uploaded.problem.errors?.file ? { logo: uploaded.problem.errors.file } : undefined };
  }
  return { ok: true, message: "Business details saved", data: undefined };
}
