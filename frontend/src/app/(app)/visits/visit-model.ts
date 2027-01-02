import type { Tone } from "@/components/ui";
import type { AuditStatus, ExpenseLine, VisitState } from "@/lib/scheduling-types";

// Words and sums shared by the office's visits pages and the auditor's own.

const clock = new Intl.DateTimeFormat("en-GB", { hour: "2-digit", minute: "2-digit", hour12: false, timeZone: "Asia/Kolkata" });

/** The time of day in India, on a 24-hour clock: 09:30. */
export function timeOf(iso: string | null | undefined): string {
  return iso ? clock.format(new Date(iso)) : "";
}

export const AUDIT_STATUS_LABELS: Record<AuditStatus, string> = {
  ReadyToSchedule: "Ready to schedule",
  Scheduled: "Scheduled",
  InProgress: "In progress",
  FieldworkDone: "Fieldwork done",
  UnderReview: "Under review",
  Returned: "Returned",
  SubmittedOnPortal: "Submitted on portal",
  ReportReleased: "Report released",
  FindingsOpen: "Findings open",
  Closed: "Closed",
  Cancelled: "Cancelled",
};

export const metres = (value: number) => `${value.toLocaleString("en-IN")} m`;

/** The pill for how an arrival was recorded. */
export function visitPill(state: VisitState, radius: number): [label: string, tone: Tone] {
  switch (state) {
    case "Manual":
      return ["Manual", "warn"];
    case "Outside":
      return [`Outside ${metres(radius)}`, "bad"];
    case "Within":
      return [`Within ${metres(radius)}`, "ok"];
    case "NoPin":
      return ["No facility pin", ""];
    default:
      return ["Pending", "warn"];
  }
}

const METRES_PER_DEGREE = 111_320;

/** Metres between two points, the way the server measures a check-in. */
export function metresBetween(from: { latitude: number; longitude: number }, to: { latitude: number; longitude: number }): number {
  const east = (to.longitude - from.longitude) * Math.cos((from.latitude * Math.PI) / 180) * METRES_PER_DEGREE;
  const north = (to.latitude - from.latitude) * METRES_PER_DEGREE;
  return Math.round(Math.hypot(east, north));
}

export const EXPENSE_ICONS: Record<string, string> = { Travel: "car", Food: "utensils", Lodging: "bed" };

/** What a claim was for, in one line: the journey first when it is travel. */
export function expenseText(expense: ExpenseLine): string {
  const journey = expense.from && expense.to ? `${expense.from} to ${expense.to}, ` : "";
  return `${journey}${expense.description}${expense.kilometres ? `, ${expense.kilometres.toLocaleString("en-IN")} km` : ""}`;
}

export const sumOf = (expenses: ExpenseLine[]) => expenses.reduce((sum, expense) => sum + expense.amount, 0);

/** Arrival times offered when Operations confirm a visit: every quarter of an hour from 06:00 to 21:45. */
export const ARRIVAL_TIMES = Array.from({ length: 64 }, (_, index) => {
  const minutes = 6 * 60 + index * 15;
  return `${String(Math.floor(minutes / 60)).padStart(2, "0")}:${String(minutes % 60).padStart(2, "0")}`;
});
