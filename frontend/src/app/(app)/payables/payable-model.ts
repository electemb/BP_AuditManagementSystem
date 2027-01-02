import { formatDate, money } from "@/lib/format";
import type { PayableDetail, PayableLine, PayoutMode } from "@/lib/scheduling-types";

export const STATUS_LABEL = { Raised: "To approve", Approved: "Ready to pay", Paid: "Paid" } as const;

export const MODES: { value: PayoutMode; label: string }[] = [
  { value: "Neft", label: "NEFT" },
  { value: "Rtgs", label: "RTGS" },
  { value: "Upi", label: "UPI" },
  { value: "Cheque", label: "Cheque" },
];

export const gross = (payable: PayableLine) => payable.fee + payable.expenses;

export type PayoutValues = { taxDeducted: string; paidOn: string; mode: string; reference: string };

export const payoutValues = (detail: PayableDetail): PayoutValues => ({ taxDeducted: String(detail.suggestedTax), paidOn: detail.today, mode: "Neft", reference: "" });

/** The same rules as the API, so most mistakes show while typing. */
export function checkPayout(values: PayoutValues, detail: PayableDetail): Record<string, string> {
  const errors: Record<string, string> = {};
  const tax = Number(values.taxDeducted || 0);
  const { fee, raisedOn } = detail.payable;
  if (!Number.isFinite(tax) || tax < 0) errors.taxDeducted = "Enter an amount, or 0.";
  else if (tax > fee) errors.taxDeducted = `The tax cannot be more than the fee of ${money(fee)}.`;
  if (!values.paidOn) errors.paidOn = "Enter the date.";
  else if (values.paidOn > detail.today || values.paidOn < raisedOn) errors.paidOn = `Choose a date from ${formatDate(raisedOn)} to today.`;
  if (!values.mode) errors.mode = "Choose how it was paid.";
  if (!values.reference.trim()) errors.reference = "Enter the UTR or reference.";
  else if (values.reference.trim().length > 60) errors.reference = "Use at most 60 characters.";
  return errors;
}
