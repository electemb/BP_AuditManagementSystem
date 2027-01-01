import type { AgreementStatus, FeeLine, QuotableEnrollment, Quotation, QuotationAmounts, QuotationStatus, QuotationTax } from "@/lib/client-types";

// The words the quotation screens use, the sums shown before a quotation is saved, and the checks on its form.

export const STATUSES: QuotationStatus[] = ["Draft", "Sent", "Negotiation", "Accepted", "Rejected", "Expired"];

export const AGREEMENT_LABELS: Record<AgreementStatus, string> = { AwaitingClient: "Awaiting client", Signed: "Signed", Withdrawn: "Withdrawn" };

export const SIGNED_FILE_HELP = "PDF, JPG or PNG, up to 10 MB";
const FILE_MAX_BYTES = 10 * 1024 * 1024;

/** A fee as it is typed: numbers stay text until the form is saved. */
export type FeeRow = { item: string; quantity: string; rate: string };

export type QuotationValues = {
  enrollmentId: string;
  quotedOn: string;
  validUntil: string;
  lines: FeeRow[];
  discountPercent: string;
  discountReason: string;
  note: string;
};

const number = (text: string) => (text.trim() === "" ? 0 : Number(text));
const isAmount = (text: string) => text.trim() !== "" && Number.isFinite(Number(text)) && Number(text) >= 0;
/** Halves round away from zero, as the server rounds them. */
const round = (amount: number) => Math.sign(amount) * Math.round(Math.abs(amount));

export const toRows = (fees: FeeLine[]): FeeRow[] => fees.map((fee) => ({ item: fee.item, quantity: String(fee.quantity), rate: String(fee.rate) }));

export const rowAmount = (row: FeeRow) => (number(row.quantity) || 0) * (number(row.rate) || 0);

/** The same sums the server makes, so the summary beside the form matches what is saved. */
export function amountsOf(lines: FeeRow[], discountPercent: string, tax: QuotationTax): QuotationAmounts {
  const subtotal = lines.reduce((sum, row) => sum + rowAmount(row), 0);
  const discount = Math.min(Math.max(number(discountPercent) || 0, 0), 100);
  const net = round(subtotal * (1 - discount / 100));
  const taxAmount = tax.treatment === "Export" ? 0 : round((net * tax.ratePercent) / 100);
  return { subtotal, discountAmount: subtotal - net, net, tax, taxAmount, total: net + taxAmount };
}

export function blankQuotation(enrollment: QuotableEnrollment | undefined, today: string, validUntil: string): QuotationValues {
  return {
    enrollmentId: enrollment?.enrollmentId ?? "",
    quotedOn: today,
    validUntil,
    lines: enrollment ? toRows(enrollment.fees) : [],
    discountPercent: "",
    discountReason: "",
    note: "",
  };
}

/** Editing starts from what is saved. A revision starts from the same fees with an empty note. */
export function valuesOf(quotation: Quotation, revision: boolean, today: string, validUntil: string): QuotationValues {
  return {
    enrollmentId: quotation.summary.enrollmentId,
    quotedOn: revision ? today : quotation.summary.quotedOn,
    validUntil: revision && quotation.summary.validUntil < today ? validUntil : quotation.summary.validUntil,
    lines: toRows(quotation.lines),
    discountPercent: quotation.summary.discountPercent ? String(quotation.summary.discountPercent) : "",
    discountReason: quotation.discountReason ?? "",
    note: revision ? "" : (quotation.note ?? ""),
  };
}

export function checkQuotation(values: QuotationValues, revision: boolean, maxDiscount: number): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.enrollmentId) errors.enrollmentId = "Choose an approved enrollment.";
  if (!values.quotedOn) errors.quotedOn = "Choose the quotation date.";
  if (!values.validUntil) errors.validUntil = "Choose the date the quotation is valid until.";
  else if (values.quotedOn && values.validUntil < values.quotedOn) errors.validUntil = "Valid until cannot be before the quotation date.";
  if (values.enrollmentId && !values.lines.length) errors.lines = "Add at least one fee.";
  values.lines.forEach((row, index) => {
    if (!row.item.trim()) errors[`lines.${index}.item`] = "Enter the item.";
    if (!isAmount(row.quantity)) errors[`lines.${index}.quantity`] = "Enter a quantity of 0 or more.";
    if (!isAmount(row.rate)) errors[`lines.${index}.rate`] = "Enter a rate of 0 or more.";
  });
  const discount = values.discountPercent.trim() === "" ? 0 : Number(values.discountPercent);
  if (!Number.isFinite(discount) || discount < 0 || discount > maxDiscount) errors.discountPercent = `Enter a discount from 0 to ${maxDiscount}.`;
  else if (discount > 0 && !values.discountReason.trim()) errors.discountReason = "Enter the reason for the discount.";
  if (revision && !values.note.trim()) errors.note = "Say what changed in this revision.";
  return errors;
}

export function quotationPayload(values: QuotationValues) {
  const discount = number(values.discountPercent);
  return {
    enrollmentId: values.enrollmentId,
    quotedOn: values.quotedOn,
    validUntil: values.validUntil,
    lines: values.lines.map((row) => ({ item: row.item.trim(), quantity: number(row.quantity), rate: number(row.rate) })),
    discountPercent: discount,
    discountReason: discount > 0 ? values.discountReason.trim() : null,
    note: values.note.trim() || null,
  };
}

/** The server names a fee's field Lines[0].Item; the form names it lines.0.item. */
export function quotationErrors(errors: Record<string, string[]>): Record<string, string[]> {
  return Object.fromEntries(
    Object.entries(errors).map(([field, messages]) => [
      field.replace(/^Lines\[(\d+)\]\.(\w)(\w*)$/, (_, index: string, first: string, rest: string) => `lines.${index}.${first.toLowerCase()}${rest}`).replace(/^\w/, (first) => first.toLowerCase()),
      messages,
    ]),
  );
}

export type SendValues = { contacts: string[]; channel: string; message: string };

/** Contacts are picked by name and role. The map gives the contact's id for each label shown. */
export function contactLabels(quotation: Quotation): Map<string, string> {
  const labels = new Map<string, string>();
  quotation.contacts.forEach((contact, index) => {
    const label = contact.role ? `${contact.name} (${contact.role})` : contact.name;
    labels.set(labels.has(label) ? `${label} ${index + 1}` : label, contact.id);
  });
  return labels;
}

export function checkSend(values: SendValues): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.contacts.length) errors.contacts = "Choose at least one contact.";
  if (!values.channel) errors.channel = "Choose a channel.";
  return errors;
}

export type AcceptValues = { method: string; signatoryName: string; date: string; file: File | null; advancePercent: string };

function checkFile(file: File | null, errors: Record<string, string>) {
  if (!file) errors.file = "Upload the signed agreement.";
  else if (file.size === 0 || file.size > FILE_MAX_BYTES) errors.file = "The file must be 10 MB or smaller, and not empty.";
}

export function checkAccept(values: AcceptValues, today: string): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.method) errors.method = "Choose how the client will sign.";
  if (values.signatoryName.trim().length < 3) errors.signatoryName = "Enter the full name of the person who signs.";
  if (!values.date) errors.date = "Choose the date.";
  else if (values.date > today) errors.date = "The date cannot be in the future.";
  if (values.method === "SignedCopy") checkFile(values.file, errors);
  const advance = Number(values.advancePercent);
  if (values.advancePercent.trim() === "" || !Number.isInteger(advance) || advance < 0 || advance > 100) errors.advancePercent = "Enter a whole percentage from 0 to 100.";
  return errors;
}

export function acceptFormData(values: AcceptValues): FormData {
  const data = new FormData();
  data.set("method", values.method);
  data.set("signatoryName", values.signatoryName.trim());
  data.set("date", values.date);
  data.set("advancePercent", values.advancePercent.trim());
  if (values.method === "SignedCopy" && values.file) data.set("file", values.file);
  return data;
}

export type SignatureValues = { date: string; file: File | null };

export function checkSignature(values: SignatureValues, today: string): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.date) errors.date = "Choose the date.";
  else if (values.date > today) errors.date = "The date cannot be in the future.";
  checkFile(values.file, errors);
  return errors;
}

export function signatureFormData(values: SignatureValues): FormData {
  const data = new FormData();
  data.set("date", values.date);
  if (values.file) data.set("file", values.file);
  return data;
}

export const clientLink = (token: string) => `${window.location.origin}/client/agreement/${token}`;
