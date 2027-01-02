"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { AuditDetail } from "@/lib/scheduling-types";
import type { CancelValues, RescheduleValues } from "./audit-model";

const audit = (id: string, rest = "") => `/audits/${encodeURIComponent(id)}${rest}`;
const terms = (values: CancelValues) => ({
  requestedBy: values.requestedBy,
  charge: values.charge.trim() ? Number(values.charge) : null,
  reason: values.reason.trim(),
});

/** The audit as it is now, for a form opened from the list. */
export async function loadAudit(auditId: string): Promise<SaveResult<AuditDetail>> {
  const result = await authedApi<AuditDetail>(audit(auditId));
  return result.ok ? { ok: true, message: "", data: result.data } : toSaveFailure(result.problem);
}

export async function rescheduleAudit(auditId: string, values: RescheduleValues): Promise<SaveResult> {
  const announced = values.communication === "Announced";
  const result = await authedApi<{ auditorKept: boolean }>(audit(auditId, "/reschedule"), {
    method: "POST",
    body: {
      dates: {
        communication: values.communication,
        windowFrom: announced ? null : values.windowFrom || null,
        windowTo: announced ? null : values.windowTo || null,
        firstDay: values.firstDay || null,
        clientConfirmed: announced && values.clientConfirmed,
      },
      ...terms(values),
    },
  });
  if (!result.ok) return toSaveFailure(result.problem);
  revalidatePath("/", "layout");
  return {
    ok: true,
    message: result.data.auditorKept ? "Audit rescheduled" : "Dates changed. The auditor is not free, so the audit needs a new one.",
    data: undefined,
  };
}

export async function reassignAudit(auditId: string, reason: string): Promise<SaveResult> {
  const result = await authedApi<AuditDetail>(audit(auditId, "/reassign"), { method: "POST", body: { reason } });
  if (!result.ok) return toSaveFailure(result.problem);
  revalidatePath("/", "layout");
  return { ok: true, message: "Auditor removed. Choose another.", data: undefined };
}

export async function cancelAudit(auditId: string, values: CancelValues): Promise<SaveResult> {
  const result = await authedApi<AuditDetail>(audit(auditId, "/cancel"), { method: "POST", body: terms(values) });
  if (!result.ok) return toSaveFailure(result.problem);
  revalidatePath("/", "layout");
  return { ok: true, message: `${result.data.number} cancelled`, data: undefined };
}
