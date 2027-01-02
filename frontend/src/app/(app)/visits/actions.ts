"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toSaveFailure, type SaveResult } from "@/lib/api";
import type { AuditVisit, ExpenseLine, MyVisit } from "@/lib/scheduling-types";
import { timeOf } from "./visit-model";

export type ManualVisitValues = { date: string; time: string; reason: string };
export type Position = { latitude: number; longitude: number };

const visit = (auditId: string, rest: string) => `/visits/${encodeURIComponent(auditId)}${rest}`;
const mine = (auditId: string, rest: string) => `/my-work/audits/${encodeURIComponent(auditId)}${rest}`;
const expense = (id: string, rest: string) => `/expenses/${encodeURIComponent(id)}${rest}`;

/** A visit changes the audit everywhere it is shown: the lists, the auditor's tabs and the audit itself. */
function refresh() {
  revalidatePath("/", "layout");
}

async function post<T>(path: string, body: unknown, message: (data: T) => string): Promise<SaveResult> {
  const result = await authedApi<T>(path, { method: "POST", body });
  refresh();
  if (!result.ok) return toSaveFailure(result.problem);
  return { ok: true, message: message(result.data), data: undefined };
}

/** Operations confirm the arrival for an auditor who could not check in. */
export async function confirmVisit(auditId: string, values: ManualVisitValues): Promise<SaveResult> {
  return post<AuditVisit>(
    visit(auditId, "/confirm"),
    { date: values.date || null, time: values.time || null, reason: values.reason.trim() },
    () => "Visit confirmed. The date is now visible to everyone with access.",
  );
}

export async function confirmFieldwork(auditId: string, reason: string): Promise<SaveResult> {
  return post<AuditVisit>(visit(auditId, "/fieldwork-done"), { reason }, () => "Fieldwork confirmed.");
}

export async function checkIn(auditId: string, position: Position): Promise<SaveResult> {
  return post<MyVisit>(mine(auditId, "/check-in"), position, (line) => `Checked in at ${timeOf(line.checkInAt)}`);
}

export async function checkOut(auditId: string, position: Position): Promise<SaveResult> {
  return post<MyVisit>(mine(auditId, "/check-out"), position, () => "Checked out. Fieldwork is done.");
}

/** The form data holds auditId, type, from, to, kilometres, spentOn, amount, description and the receipt as file. */
export async function submitExpense(data: FormData): Promise<SaveResult> {
  return post<ExpenseLine>("/my-work/expenses", data, () => "Expense submitted");
}

export async function approveExpense(id: string): Promise<SaveResult> {
  return post<ExpenseLine>(expense(id, "/approve"), undefined, () => "Expense approved");
}

export async function approveExpenses(ids: string[]): Promise<SaveResult> {
  return post<{ approved: number }>("/expenses/approve", { ids }, (done) => (done.approved === 1 ? "Expense approved" : `${done.approved} expenses approved`));
}

export async function rejectExpense(id: string, reason: string): Promise<SaveResult> {
  return post<ExpenseLine>(expense(id, "/reject"), { reason }, () => "Expense rejected");
}
