"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { Lead, LeadStage } from "@/lib/client-types";
import type { RevealResult } from "@/components/data";

export type LeadInput = {
  businessName: string;
  schemeCode: string;
  source: string;
  country: string;
  city: string;
  workers: string;
  estimatedValue: string;
  contactName: string;
  jobTitle: string;
  phone: string;
  email: string;
  consent: boolean;
  ownerId: string;
  stage: LeadStage;
  lostReason: string;
  nextFollowUpOn: string;
  notes: string;
};

export type ActivityInput = { type: string; occurredOn: string; nextFollowUpOn: string; stage: string; summary: string };

function refresh(id?: string) {
  revalidatePath("/leads");
  revalidatePath("/follow-ups");
  if (id) revalidatePath(`/leads/${id}`);
}

const numberOrNull = (text: string) => (text.trim() === "" ? null : Number(text.replace(/,/g, "")));
const path = (id: string, rest = "") => `/leads/${encodeURIComponent(id)}${rest}`;

export async function saveLead(id: string | null, input: LeadInput): Promise<SaveResult<string>> {
  const lost = input.stage === "Lost";
  const result = await authedApi<Lead>(id ? path(id) : "/leads", {
    method: id ? "PUT" : "POST",
    body: {
      ...input,
      workers: numberOrNull(input.workers),
      estimatedValue: numberOrNull(input.estimatedValue),
      ownerId: input.ownerId || null,
      lostReason: lost ? input.lostReason : null,
      nextFollowUpOn: lost ? null : input.nextFollowUpOn || null,
    },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(result.data.id);
  return { ok: true, message: id ? "Lead saved" : "Lead added", data: result.data.id };
}

export async function logActivity(id: string, input: ActivityInput): Promise<SaveResult> {
  const result = await authedApi<Lead>(path(id, "/activities"), {
    method: "POST",
    body: { ...input, nextFollowUpOn: input.nextFollowUpOn || null, stage: input.stage || null },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(id);
  return { ok: true, message: "Activity logged", data: undefined };
}

export async function moveLead(id: string, name: string, stage: LeadStage): Promise<SaveResult> {
  const result = await authedApi<Lead>(path(id, "/stage"), { method: "POST", body: { stage, lostReason: null } });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(id);
  return { ok: true, message: `${name} moved to ${stage}`, data: undefined };
}

export async function moveFollowUp(id: string, nextFollowUpOn: string): Promise<SaveResult> {
  const result = await authedApi<Lead>(path(id, "/follow-up"), { method: "PUT", body: { nextFollowUpOn } });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh(id);
  return { ok: true, message: "Follow-up moved", data: undefined };
}

export async function assignLeads(leadIds: string[], ownerId: string, ownerName: string): Promise<SaveResult> {
  const result = await authedApi<void>("/leads/assign", { method: "POST", body: { leadIds, ownerId } });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  return { ok: true, message: `${leadIds.length} ${leadIds.length === 1 ? "lead" : "leads"} assigned to ${ownerName}`, data: undefined };
}

export async function deleteLead(id: string): Promise<SaveResult> {
  const result = await authedApi<void>(path(id), { method: "DELETE" });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  return { ok: true, message: "Lead deleted", data: undefined };
}

export async function revealLead(id: string, field: "phone" | "email", reason: string): Promise<RevealResult> {
  const result = await authedApi<{ value: string }>(path(id, "/reveal"), { method: "POST", body: { field, reason } });
  return result.ok ? { ok: true, value: result.data.value } : { ok: false, message: result.problem.detail };
}
