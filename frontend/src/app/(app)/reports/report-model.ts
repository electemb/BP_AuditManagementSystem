import { SEVERITY_ORDER } from "./severity";

export type ReportTab = "pipeline" | "allocation" | "utilisation" | "scheduling" | "quality" | "findings" | "finance" | "compliance";

export const TAB_LABELS: Record<ReportTab, string> = {
  pipeline: "Pipeline",
  allocation: "Allocation",
  utilisation: "Auditor utilisation",
  scheduling: "Scheduling",
  quality: "Quality",
  findings: "Findings",
  finance: "Finance",
  compliance: "Compliance",
};

/** What the reader chose. No scheme means every scheme; an empty date means no limit on that side. */
export type ReportFilter = { schemes: string[]; from: string; to: string };

const INDIA_OFFSET_MS = 5.5 * 60 * 60 * 1000;

/** The day of a moment, in India. */
export const dayOf = (moment: string) => new Date(Date.parse(moment) + INDIA_OFFSET_MS).toISOString().slice(0, 10);

/** Whether a record counts: its scheme was chosen, and its day is in the period. A record without a day counts in every period. */
export function counts(filter: ReportFilter, scheme: string | null, day: string | null): boolean {
  if (filter.schemes.length && (scheme === null || !filter.schemes.includes(scheme))) return false;
  return day === null || ((!filter.from || day >= filter.from) && (!filter.to || day <= filter.to));
}

export const sum = <T,>(rows: T[], of: (row: T) => number) => rows.reduce((total, row) => total + of(row), 0);

export const percent = (part: number, whole: number) => (whole ? `${Math.round((part / whole) * 100)}%` : "None yet");

/** Days from the first date to the second. */
export const daysBetween = (from: string, to: string) => Math.round((Date.parse(to) - Date.parse(from)) / 86_400_000);

/** Days of a period, both ends counted, that fall inside the chosen dates. */
export function daysInside(filter: ReportFilter, from: string, to: string): number {
  const first = filter.from && filter.from > from ? filter.from : from;
  const last = filter.to && filter.to < to ? filter.to : to;
  return first > last ? 0 : daysBetween(first, last) + 1;
}

const MONTHS = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

/** The six months that end with the given day, as 2027-01 and a name. */
export function sixMonths(last: string): { key: string; label: string }[] {
  const year = Number(last.slice(0, 4));
  const month = Number(last.slice(5, 7)) - 1;
  return [5, 4, 3, 2, 1, 0].map((back) => {
    const date = new Date(Date.UTC(year, month - back, 1));
    return { key: date.toISOString().slice(0, 7), label: MONTHS[date.getUTCMonth()] };
  });
}

/** The most serious first, as far as the names are known; others follow by name. */
export function bySeverity(a: string, b: string): number {
  const rank = (name: string) => {
    const index = SEVERITY_ORDER.indexOf(name);
    return index < 0 ? SEVERITY_ORDER.length : index;
  };
  return rank(a) - rank(b) || a.localeCompare(b);
}
