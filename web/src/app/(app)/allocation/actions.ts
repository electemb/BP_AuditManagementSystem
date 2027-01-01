"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { AllocationDetail, OfferLine } from "@/lib/scheduling-types";
import type { DateValues, OfferValues, ReplyValues } from "./allocation-model";

function refresh() {
  revalidatePath("/allocation", "layout");
  revalidatePath("/offers");
}

const audit = (id: string, rest: string) => `/allocation/${encodeURIComponent(id)}${rest}`;
const offer = (id: string, rest: string) => `/offers/${encodeURIComponent(id)}${rest}`;

export async function setDates(auditId: string, values: DateValues): Promise<SaveResult> {
  const announced = values.communication === "Announced";
  const result = await authedApi<AllocationDetail>(audit(auditId, "/dates"), {
    method: "PUT",
    body: {
      communication: values.communication,
      windowFrom: announced ? null : values.windowFrom || null,
      windowTo: announced ? null : values.windowTo || null,
      firstDay: values.firstDay || null,
      clientConfirmed: announced && values.clientConfirmed,
    },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  return { ok: true, message: "Dates saved", data: undefined };
}

export async function sendOffer(auditId: string, auditorId: string, external: boolean, values: OfferValues): Promise<SaveResult> {
  const result = await authedApi<OfferLine>(audit(auditId, "/offers"), {
    method: "POST",
    body: {
      auditorId,
      fee: external ? Number(values.fee) : null,
      expiresInHours: Number(values.expiresInHours),
      channels: values.channels,
      note: values.note.trim() || null,
    },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  return { ok: true, message: `Offer sent to ${result.data.auditorName}`, data: undefined };
}

async function change(path: string, body: unknown, message: (line: OfferLine) => string): Promise<SaveResult<OfferLine>> {
  const result = await authedApi<OfferLine>(path, { method: "POST", body });
  if (!result.ok) return toSaveFailure(result.problem);
  refresh();
  return { ok: true, message: message(result.data), data: result.data };
}

export async function remindOffer(offerId: string): Promise<SaveResult<OfferLine>> {
  return change(offer(offerId, "/remind"), undefined, (line) => `Reminder queued for ${line.auditorName}`);
}

export async function recordReply(offerId: string, values: ReplyValues): Promise<SaveResult<OfferLine>> {
  const accepted = values.reply === "Accepted";
  return change(
    offer(offerId, "/reply"),
    { reply: values.reply, channel: values.channel, conflictConfirmed: accepted && values.conflictConfirmed, reason: accepted ? null : values.reason },
    (line) => (accepted ? `${line.auditorName} is booked for ${line.auditNumber}` : "Declined. Choose another auditor."),
  );
}

export async function withdrawOffer(offerId: string): Promise<SaveResult<OfferLine>> {
  return change(offer(offerId, "/withdraw"), undefined, () => "Offer withdrawn");
}

export async function removeAuditor(offerId: string, reason: string): Promise<SaveResult<OfferLine>> {
  return change(offer(offerId, "/remove-auditor"), { reason }, () => "Auditor removed. Choose another.");
}

export async function saveAllocationSettings(values: { rotationMonths: string; offerExpiryHours: string }): Promise<SaveResult> {
  const result = await authedApi("/allocation-settings", {
    method: "PUT",
    body: { rotationMonths: Number(values.rotationMonths), offerExpiryHours: Number(values.offerExpiryHours) },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  revalidatePath("/org-settings");
  refresh();
  return { ok: true, message: "Allocation settings saved", data: undefined };
}
