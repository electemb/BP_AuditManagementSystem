"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import { plural } from "@/lib/format";
import type { AuditFindings, FindingStatus } from "@/lib/scheduling-types";
import type { FindingValues } from "./finding-model";

/** A finding can move its audit on, so everything that shows the audit is read again. */
async function save<T>(path: string, method: "POST" | "PUT", body: unknown, message: (data: T) => string): Promise<SaveResult> {
  const result = await authedApi<T>(`/findings${path}`, { method, body });
  revalidatePath("/", "layout");
  if (!result.ok) return toSaveFailure(result.problem);
  return { ok: true, message: message(result.data), data: undefined };
}

const body = (values: FindingValues) => ({ reference: values.reference.trim(), title: values.title.trim(), severity: values.severity, dueOn: values.dueOn });

/** What the form needs to know of an audit that was chosen from the list of findings. */
export async function loadFindings(auditId: string): Promise<SaveResult<AuditFindings>> {
  const result = await authedApi<AuditFindings>(`/findings/audits/${encodeURIComponent(auditId)}`);
  return result.ok ? { ok: true, message: "", data: result.data } : toSaveFailure(result.problem);
}

export async function addFinding(auditId: string, values: FindingValues): Promise<SaveResult> {
  return save(`/audits/${encodeURIComponent(auditId)}`, "POST", body(values), () => "Finding saved");
}

export async function changeFinding(id: string, values: FindingValues): Promise<SaveResult> {
  return save(`/${encodeURIComponent(id)}`, "PUT", body(values), () => "Finding saved");
}

const MOVED: Record<FindingStatus, string> = { Open: "Finding opened again", Submitted: "Finding marked as submitted", Closed: "Finding marked as closed" };

export async function moveFinding(id: string, status: FindingStatus): Promise<SaveResult> {
  return save(`/${encodeURIComponent(id)}/status`, "POST", { status }, () => MOVED[status]);
}

export async function closeFindings(ids: string[]): Promise<SaveResult> {
  return save<{ done: number }>("/close", "POST", { ids }, ({ done }) => `${plural(done, "finding")} closed`);
}

export async function remindFindings(ids: string[]): Promise<SaveResult> {
  return save<{ done: number }>("/remind", "POST", { ids }, ({ done }) => `Reminders queued for ${plural(done, "finding")}`);
}

export async function closeAudit(auditId: string, number: string): Promise<SaveResult> {
  return save(`/audits/${encodeURIComponent(auditId)}/close`, "POST", undefined, () => `${number} closed`);
}
