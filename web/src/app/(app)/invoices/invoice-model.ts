import type { CreditNoteReason, ProformaStatus, TaxTreatment } from "@/lib/client-types";
import { moneyIn } from "@/lib/format";

// Labels and checks shared by the tax invoice screens.

export const INVOICE_LABELS: Record<ProformaStatus, string> = { Unpaid: "Unpaid", PartPaid: "Part paid", Overdue: "Overdue", Paid: "Paid" };

export const GST_LABELS: Record<TaxTreatment, string> = { IntraState: "CGST and SGST", InterState: "IGST", Export: "Export, LUT" };

export const REASON_LABELS: Record<CreditNoteReason, string> = {
  AuditCancelled: "Audit cancelled",
  AuditRescheduled: "Audit rescheduled",
  LodgingOrTravelNotUsed: "Lodging or travel not used",
  BillingError: "Billing error",
};

export type CreditNoteValues = { amount: string; issuedOn: string; reason: string; notes: string };

/** Today in India, where the invoices are dated. */
export const todayInIndia = () => new Intl.DateTimeFormat("en-CA", { timeZone: "Asia/Kolkata" }).format(new Date());

export function checkCreditNote(values: CreditNoteValues, invoice: { creditLimit: number; currency: string; issuedOn: string }, today: string): Record<string, string> {
  const errors: Record<string, string> = {};
  const amount = Number(values.amount);
  if (!/^\d+(\.\d{1,2})?$/.test(values.amount.trim()) || amount <= 0) errors.amount = "Enter the amount, with tax.";
  else if (amount > invoice.creditLimit) errors.amount = `This is more than the ${moneyIn(invoice.creditLimit, invoice.currency)} left to credit on this invoice.`;
  if (!values.issuedOn) errors.issuedOn = "Choose the date.";
  else if (values.issuedOn > today) errors.issuedOn = "The date cannot be in the future.";
  else if (values.issuedOn < invoice.issuedOn) errors.issuedOn = "The date cannot be before the invoice date.";
  if (!values.reason) errors.reason = "Choose the reason.";
  if (values.notes.length > 500) errors.notes = "Keep the notes to 500 characters.";
  return errors;
}
