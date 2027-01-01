"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { Facility } from "@/lib/client-types";
import { facilityBody, type FacilityInput } from "./facility-model";

function refresh(facility?: Facility) {
  revalidatePath("/facilities");
  revalidatePath("/companies");
  if (facility) {
    revalidatePath(`/facilities/${facility.id}`);
    revalidatePath(`/companies/${facility.companyId}`);
  }
}

export async function saveFacility(id: string | null, input: FacilityInput): Promise<SaveResult<string>> {
  const result = await authedApi<Facility>(id ? `/facilities/${encodeURIComponent(id)}` : "/facilities", {
    method: id ? "PUT" : "POST",
    body: facilityBody(input, input.companyId),
  });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(result.data);
  return { ok: true, message: id ? "Facility saved" : "Facility added", data: result.data.id };
}

export async function deleteFacility(id: string): Promise<SaveResult> {
  const result = await authedApi<void>(`/facilities/${encodeURIComponent(id)}`, { method: "DELETE" });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  return { ok: true, message: "Facility deleted", data: undefined };
}
