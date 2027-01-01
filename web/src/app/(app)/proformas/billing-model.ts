import type { BankAccount, PayableProforma, ProformaStatus } from "@/lib/client-types";
import { moneyIn } from "@/lib/format";

// What the billing forms hold while they are typed, and the checks that run before saving.

export const PROFORMA_LABELS: Record<ProformaStatus, string> = { Unpaid: "Unpaid", PartPaid: "Part paid", Overdue: "Overdue", Paid: "Paid" };

export const FILE_HELP = "PDF, JPG or PNG, up to 10 MB";
const FILE_MAX_BYTES = 10 * 1024 * 1024;

export const sign = (currency: string) => (currency === "USD" ? "$" : "\u20B9");

export type PaymentValues = {
  proformaId: string;
  amount: string;
  receivedOn: string;
  mode: string;
  reference: string;
  bankAccountId: string;
  file: File | null;
};

/** The account a payment in this currency would go to: the only one, or none chosen yet. */
export function accountFor(accounts: BankAccount[], currency: string | undefined): string {
  const matching = accounts.filter((account) => account.currency === currency);
  return matching.length === 1 ? matching[0].id : "";
}

export function paymentValues(proforma: PayableProforma | undefined, accounts: BankAccount[], today: string): PaymentValues {
  return {
    proformaId: proforma?.id ?? "",
    amount: proforma ? String(proforma.due) : "",
    receivedOn: today,
    mode: "Neft",
    reference: "",
    bankAccountId: accountFor(accounts, proforma?.currency),
    file: null,
  };
}

function checkOptionalFile(file: File | null, errors: Record<string, string>) {
  if (file && (file.size === 0 || file.size > FILE_MAX_BYTES)) errors.file = "The file must be 10 MB or smaller, and not empty.";
}

export function checkPayment(values: PaymentValues, proformas: PayableProforma[], today: string): Record<string, string> {
  const errors: Record<string, string> = {};
  const proforma = proformas.find((item) => item.id === values.proformaId);
  if (!proforma) errors.proformaId = "Choose the proforma this payment is for.";
  const amount = Number(values.amount);
  if (values.amount.trim() === "" || !Number.isFinite(amount) || amount <= 0 || !/^\d+(\.\d{1,2})?$/.test(values.amount.trim())) errors.amount = "Enter the amount received.";
  else if (proforma && amount > proforma.outstanding) errors.amount = `This is more than the ${moneyIn(proforma.outstanding, proforma.currency)} still due.`;
  if (!values.receivedOn) errors.receivedOn = "Choose the date the money was received.";
  else if (values.receivedOn > today) errors.receivedOn = "The date cannot be in the future.";
  if (!values.mode) errors.mode = "Choose how the money was paid.";
  const reference = values.reference.trim();
  if (reference.length < 4 || reference.length > 60) errors.reference = "Enter the UTR or reference, 4 to 60 characters.";
  if (!values.bankAccountId) errors.bankAccountId = "Choose the bank account the money arrived in.";
  checkOptionalFile(values.file, errors);
  return errors;
}

export function paymentFormData(values: PaymentValues): FormData {
  const data = new FormData();
  data.set("proformaId", values.proformaId);
  data.set("amount", values.amount.trim());
  data.set("receivedOn", values.receivedOn);
  data.set("mode", values.mode);
  data.set("reference", values.reference.trim());
  data.set("bankAccountId", values.bankAccountId);
  if (values.file) data.set("file", values.file);
  return data;
}

export type CreditValues = { proformaId: string; payBy: string; reason: string; file: File | null };

export function checkCredit(values: CreditValues, today: string): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.proformaId) errors.proformaId = "Choose the proforma.";
  if (!values.payBy) errors.payBy = "Choose the date the client will pay by.";
  else if (values.payBy < today) errors.payBy = "The date cannot be in the past.";
  if (values.reason.trim().length < 4) errors.reason = "Enter a reason of at least 4 characters.";
  checkOptionalFile(values.file, errors);
  return errors;
}

export function creditFormData(values: CreditValues): FormData {
  const data = new FormData();
  data.set("payBy", values.payBy);
  data.set("reason", values.reason.trim());
  if (values.file) data.set("file", values.file);
  return data;
}

export type AdvanceValues = { advancePercent: string; dueOn: string };

export function checkAdvance(values: AdvanceValues, issuedOn: string): Record<string, string> {
  const errors: Record<string, string> = {};
  const percent = Number(values.advancePercent);
  if (values.advancePercent.trim() === "" || !Number.isInteger(percent) || percent < 1 || percent > 100) errors.advancePercent = "Enter a whole percentage from 1 to 100.";
  if (!values.dueOn) errors.dueOn = "Choose the due date.";
  else if (values.dueOn < issuedOn) errors.dueOn = "The due date cannot be before the proforma date.";
  return errors;
}

/** The advance a percentage gives, rounded the way the proforma rounds it. */
export const advanceOf = (total: number, percent: number) => Math.round((total * percent) / 100);
