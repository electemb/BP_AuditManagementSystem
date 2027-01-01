"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import { formatDate } from "@/lib/format";

type Reply = { status: "Accepted" | "Declined"; firstDay: string | null };

export type AcceptValues = { conflict: string; details: string; agreed: boolean };
export type DeclineValues = { reason: string; details: string };

const url = (offerId: string, answer: "accept" | "decline") => `/my-work/offers/${encodeURIComponent(offerId)}/${answer}`;

/** The tab count, the offers, the booked audits and the dates all change with an answer. */
function refresh() {
  revalidatePath("/", "layout");
}

/** Accepts the offer. An auditor who has a conflict declines instead, and the conflict goes on their record. */
export async function acceptOffer(offerId: string, values: AcceptValues): Promise<SaveResult<boolean>> {
  const conflict = values.conflict === "yes";
  const result = await authedApi<Reply>(url(offerId, "accept"), {
    method: "POST",
    body: { conflict: values.conflict ? conflict : null, conflictDetails: conflict ? values.details : null, agreed: !conflict && values.agreed },
  });
  refresh();
  if (!result.ok) return toSaveFailure(result.problem);
  const accepted = result.data.status === "Accepted";
  return {
    ok: true,
    message: accepted
      ? `Offer accepted.${result.data.firstDay ? ` The date is ${formatDate(result.data.firstDay)}.` : ""}`
      : "Conflict recorded. The offer went back to Operations.",
    data: accepted,
  };
}

export async function declineOffer(offerId: string, values: DeclineValues): Promise<SaveResult> {
  const result = await authedApi<Reply>(url(offerId, "decline"), { method: "POST", body: { reason: values.reason, details: values.details.trim() || null } });
  refresh();
  if (!result.ok) return toSaveFailure(result.problem);
  return { ok: true, message: "Offer declined. Operations has been told.", data: undefined };
}
