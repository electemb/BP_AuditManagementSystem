import type { AllocationDetail, AuditDateView, Communication } from "@/lib/scheduling-types";
import { formatDate } from "@/lib/format";

export const COMMUNICATION_LABELS: Record<Communication, string> = {
  Announced: "Announced",
  SemiAnnounced: "Semi-announced",
  Unannounced: "Unannounced",
};

export const REPLY_CHANNELS = ["WhatsApp", "Email", "Phone", "In person"];
export const SEND_CHANNELS = ["In-app", "Email", "WhatsApp"];
export const DECLINE_REASONS = ["Not available", "Already travelling that week", "Too far", "Fee too low", "Conflict of interest", "Other"];
export const EXPIRY_CHOICES = [24, 48, 72];

/** "12 Jan" from a date: short, for a range inside a badge. */
export const shortDay = (iso: string) => formatDate(iso).slice(0, 6);

export const rangeText = (date: AuditDateView) => (date.windowFrom && date.windowTo ? `${formatDate(date.windowFrom)} to ${formatDate(date.windowTo)}` : null);

export type DateValues = { communication: string; windowFrom: string; windowTo: string; firstDay: string; clientConfirmed: boolean };

export function dateValues(audit: AllocationDetail): DateValues {
  return {
    communication: audit.edit?.communication ?? "",
    windowFrom: audit.edit?.windowFrom ?? "",
    windowTo: audit.edit?.windowTo ?? "",
    firstDay: audit.edit?.firstDay ?? "",
    clientConfirmed: audit.edit?.clientConfirmed ?? false,
  };
}

const addDays = (iso: string, days: number) => {
  const date = new Date(`${iso}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
};

export function checkDates(values: DateValues, audit: AllocationDetail): Record<string, string> {
  const errors: Record<string, string> = {};
  const secret = values.communication === "SemiAnnounced" || values.communication === "Unannounced";
  if (!values.communication) errors.communication = "Select how the client is told.";
  else if (secret && !audit.can.setSecretDates) errors.communication = "Only Operations can set a secret date.";
  if (secret) {
    if (!values.windowFrom) errors.windowFrom = "Choose the first day of the date range.";
    if (!values.windowTo) errors.windowTo = "Choose the last day of the date range.";
    else if (values.windowFrom && values.windowTo < values.windowFrom) errors.windowTo = "The last day cannot be before the first.";
  }
  if (!values.firstDay) errors.firstDay = "Choose the first day on site.";
  else if (values.firstDay < audit.today) errors.firstDay = "The first day cannot be in the past.";
  else if (secret && values.windowFrom && values.windowTo && (values.firstDay < values.windowFrom || values.firstDay > values.windowTo)) {
    errors.firstDay = "Choose a day inside the date range.";
  } else if (values.communication !== "Unannounced") {
    const last = addDays(values.firstDay, audit.manDays - 1);
    const closed = audit.closedDays.find((period) => period.from <= last && values.firstDay <= period.to);
    if (closed) errors.firstDay = `The factory is closed from ${formatDate(closed.from)} to ${formatDate(closed.to)}.`;
  }
  return errors;
}

export type OfferValues = { fee: string; expiresInHours: string; channels: string[]; note: string };
export type ReplyValues = { reply: string; channel: string; conflictConfirmed: boolean; reason: string };

export function checkFee(fee: string, external: boolean): string | null {
  if (!external) return null;
  const amount = Number(fee);
  return /^\d+(\.\d{1,2})?$/.test(fee.trim()) && amount <= 10_000_000 ? null : "Enter the fee in rupees.";
}
