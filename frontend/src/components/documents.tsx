import type { ReactNode } from "react";
import type { AgreementStatus, AgreementTerms, BankAccount, DocumentParties, FeeLine, Payment, QuotationAmounts, QuotationTax } from "@/lib/client-types";
import { amountInWords, formatDate, moneyIn } from "@/lib/format";

// The printable quotation and offer agreement. The same markup is shown to employees,
// printed, and shown to the client on the signing link.

const LINE = { borderTop: "1.5px solid #1B2B4B", paddingTop: 8 } as const;

function DocumentTop({ title, number, parties, rows }: { title: string; number: string; parties: DocumentParties; rows: [label: string, value: ReactNode][] }) {
  const organisation = parties.organisation;
  const registration = [organisation.gstin && `GSTIN ${organisation.gstin}`, organisation.pan && `PAN ${organisation.pan}`].filter(Boolean).join(", ");
  const reach = [organisation.email, organisation.phone].filter(Boolean).join(", ");
  return (
    <div className="top2" style={{ flexWrap: "nowrap" }}>
      <div className="row top" style={{ flex: 1, minWidth: 0 }}>
        {/* eslint-disable-next-line @next/next/no-img-element -- the organisation's own logo, served by this application */}
        <img src="/branding/logo" alt="" style={{ maxWidth: 118, maxHeight: 86, objectFit: "contain", flex: "none", marginRight: 8 }} />
        <div>
          <b style={{ fontSize: 16 }}>{organisation.name}</b>
          <br />
          <span className="muted">
            {[organisation.address, registration, reach].filter(Boolean).map((line, index) => (
              <span key={index}>
                {index > 0 ? <br /> : null}
                {line}
              </span>
            ))}
          </span>
        </div>
      </div>
      <div style={{ textAlign: "right" }}>
        <h1>{title}</h1>
        <b className="num">{number}</b>
        {rows.map(([label, value]) => (
          <div key={label}>
            <span className="muted">{label}</span> {value}
          </div>
        ))}
      </div>
    </div>
  );
}

function DocumentParty({ parties }: { parties: DocumentParties }) {
  const { billTo, audit } = parties;
  return (
    <div className="two">
      <div>
        <span className="muted">Bill to</span>
        <br />
        <b>{billTo.name}</b>
        <br />
        {billTo.address ? (
          <>
            {billTo.address}
            <br />
          </>
        ) : null}
        {billTo.region}
        {billTo.taxId ? (
          <>
            <br />
            {billTo.taxLabel} {billTo.taxId}
          </>
        ) : null}
      </div>
      <div>
        <span className="muted">Audit</span>
        <br />
        <b>{audit.schemeName}</b>
        <br />
        {audit.facilityName}
        <br />
        {audit.place}
        <br />
        {audit.supplyLine}
      </div>
    </div>
  );
}

/** The tax lines of a total: nothing for an export, CGST and SGST in the same state, IGST otherwise. */
export function taxRows(tax: QuotationTax, amount: number, currency: string): [label: string, value: string][] {
  if (tax.treatment === "Export") return [["GST", "Export under LUT, no tax"]];
  if (tax.treatment === "IntraState") {
    const half = `${tax.ratePercent / 2}%`;
    return [
      [`CGST ${half}`, moneyIn(amount / 2, currency)],
      [`SGST ${half}`, moneyIn(amount / 2, currency)],
    ];
  }
  return [[`IGST ${tax.ratePercent}%`, moneyIn(amount, currency)]];
}

export const TAX_SENTENCE: Record<QuotationTax["treatment"], string> = {
  IntraState: "Same state, so CGST and SGST apply.",
  InterState: "Another state, so IGST applies.",
  Export: "Export client, billed in USD under LUT.",
};

/** The rows of a total, for the printed document and the summary panels alike. */
export function totalRows(amounts: QuotationAmounts, discountPercent: number, currency: string): [label: string, value: string][] {
  return [
    ["Subtotal", moneyIn(amounts.subtotal, currency)],
    ...(discountPercent > 0 ? ([[`Discount ${discountPercent}%`, `-${moneyIn(amounts.discountAmount, currency)}`]] as [string, string][]) : []),
    ...taxRows(amounts.tax, amounts.taxAmount, currency),
  ];
}

type FeeTableProps = {
  parties: DocumentParties;
  lines: (FeeLine & { amount: number })[];
  amounts: QuotationAmounts;
  discountPercent: number;
  currency: string;
  /** Plain lines under the total, such as what has been received. */
  after?: [label: string, value: string][];
  /** One more line under the total, such as the advance due. */
  extra?: [label: string, value: string];
};

/** The fee lines and the totals under them, the same on a quotation and a proforma. */
function FeeTable({ parties, lines, amounts, discountPercent, currency, after, extra }: FeeTableProps) {
  return (
    <>
      <table>
        <thead>
          <tr>
            <th>Description</th>
            <th className="r">SAC</th>
            <th className="r">Qty</th>
            <th className="r">Rate</th>
            <th className="r">Amount</th>
          </tr>
        </thead>
        <tbody>
          {lines.map((line, index) => (
            <tr key={index}>
              <td>{line.item}</td>
              <td className="r">{parties.sacCode}</td>
              <td className="r">{line.quantity}</td>
              <td className="r">{moneyIn(line.rate, currency)}</td>
              <td className="r">{moneyIn(line.amount, currency)}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <div className="tots">
        {totalRows(amounts, discountPercent, currency).map(([label, value]) => (
          <div key={label}>
            <span>{label}</span>
            <span>{value}</span>
          </div>
        ))}
        <div className="big">
          <span>Total</span>
          <span>{moneyIn(amounts.total, currency)}</span>
        </div>
        {after?.map(([label, value]) => (
          <div key={label}>
            <span>{label}</span>
            <span>{value}</span>
          </div>
        ))}
        {extra ? (
          <div className="big">
            <span>{extra[0]}</span>
            <span>{extra[1]}</span>
          </div>
        ) : null}
      </div>
    </>
  );
}

export function QuotationDocument({
  number,
  revision,
  quotedOn,
  validUntil,
  parties,
  lines,
  amounts,
  discountPercent,
  currency,
  advancePercent,
}: {
  number: string;
  revision: number;
  quotedOn: string;
  validUntil: string;
  parties: DocumentParties;
  lines: (FeeLine & { amount: number })[];
  amounts: QuotationAmounts;
  discountPercent: number;
  currency: string;
  advancePercent: number;
}) {
  return (
    <article className="paper">
      <DocumentTop
        title="Quotation"
        number={number}
        parties={parties}
        rows={[
          ["Revision", revision],
          ["Date", formatDate(quotedOn)],
          ["Valid until", formatDate(validUntil)],
        ]}
      />
      <DocumentParty parties={parties} />
      <FeeTable parties={parties} lines={lines} amounts={amounts} discountPercent={discountPercent} currency={currency} />
      <h3>Terms</h3>
      <p>The advance is {advancePercent}% before the audit is scheduled. Travel is charged as quoted. This quotation lapses after the date above.</p>
    </article>
  );
}

export function AgreementDocument({
  number,
  status,
  terms,
  agreementDate,
  signedOn,
  signedByName,
  signedOnPaper,
}: {
  number: string;
  status: AgreementStatus;
  terms: AgreementTerms;
  agreementDate: string;
  signedOn: string | null;
  signedByName: string | null;
  /** The client signed a paper copy that was uploaded, instead of signing through the link. */
  signedOnPaper?: boolean;
}) {
  const { parties, currency } = terms;
  const days = `${terms.manDays} ${terms.manDays === 1 ? "man-day" : "man-days"}`;
  return (
    <article className="paper">
      <DocumentTop
        title="Offer agreement"
        number={number}
        parties={parties}
        rows={[
          ["Quotation", terms.quotationNumber],
          ["Date", formatDate(signedOn ?? agreementDate)],
        ]}
      />
      <DocumentParty parties={parties} />
      <h3>1. Scope</h3>
      <p>
        {parties.organisation.name} will carry out one {parties.audit.schemeName} audit at {parties.audit.facilityName} over {days}. The audit is recorded on
        the {parties.audit.portalName} portal.
      </p>
      <h3>2. Fee</h3>
      <p>
        {moneyIn(terms.netAmount, currency)}
        {currency === "USD" ? "" : " plus GST"}, total {moneyIn(terms.totalAmount, currency)}. The advance is due before scheduling.
      </p>
      <h3>3. Cancellation and rescheduling</h3>
      <p>No charge up to 10 days before the audit. After that, 25% of the fee, or 50% within 3 days. Travel already booked is charged at cost.</p>
      <h3>4. Confidentiality</h3>
      <p>Both parties keep audit information confidential, except where the scheme or the law requires disclosure.</p>
      <h3>5. Personal data</h3>
      <p>
        Personal data is processed only for this audit under privacy notice {terms.privacyNoticeVersion} and kept for the periods stated there. Data region:{" "}
        {terms.dataRegion}.
      </p>
      <h3>6. Independence</h3>
      <p>The auditor must have no conflict of interest with the facility, its company or the paying party.</p>
      <div className="two" style={{ marginTop: 36 }}>
        <div style={LINE}>
          For {parties.organisation.name}
          <br />
          <b>{terms.ownerName}</b>
        </div>
        <div style={LINE}>
          For {terms.clientLegalName}
          <br />
          {status === "Signed" ? (
            <>
              <b>{signedOnPaper ? "Signed copy on file" : "Signed electronically"}</b>
              <br />
              <span className="muted">
                {signedByName ? `${signedByName}, ` : ""}
                {formatDate(signedOn)}
              </span>
            </>
          ) : (
            <span className="muted">{status === "Withdrawn" ? "Withdrawn before signing" : "Awaiting signature"}</span>
          )}
        </div>
      </div>
    </article>
  );
}

function PayTo({ payTo }: { payTo: BankAccount | null }) {
  return (
    <>
      <h3>Pay to</h3>
      {payTo ? (
        <p>
          {payTo.bankName}, account {payTo.accountNumber}
          {payTo.accountName ? ` in the name of ${payTo.accountName}` : ""}
          {payTo.ifsc ? `, IFSC ${payTo.ifsc}` : ""}
          {payTo.swift ? `, SWIFT ${payTo.swift}` : ""}
        </p>
      ) : (
        <p className="muted">Bank details will be sent separately.</p>
      )}
    </>
  );
}

/** The request for the advance. It is not a tax invoice. */
export function ProformaDocument({
  number,
  issuedOn,
  dueOn,
  advancePercent,
  advanceAmount,
  payTo,
  ...fees
}: Omit<FeeTableProps, "extra" | "after"> & { number: string; issuedOn: string; dueOn: string; advancePercent: number; advanceAmount: number; payTo: BankAccount | null }) {
  return (
    <article className="paper">
      <DocumentTop
        title="Proforma invoice"
        number={number}
        parties={fees.parties}
        rows={[
          ["Date", formatDate(issuedOn)],
          ["Due", formatDate(dueOn)],
        ]}
      />
      <DocumentParty parties={fees.parties} />
      <FeeTable {...fees} extra={[`Advance due, ${advancePercent}%`, moneyIn(advanceAmount, fees.currency)]} />
      <PayTo payTo={payTo} />
      <p className="muted">This is not a tax invoice. A tax invoice follows once payment is received.</p>
    </article>
  );
}

/** The original GST tax invoice, with what has been received and credited against it. */
export function InvoiceDocument({
  number,
  issuedOn,
  dueOn,
  received,
  credited,
  balance,
  lutNumber,
  payTo,
  ...fees
}: Omit<FeeTableProps, "extra" | "after"> & {
  number: string;
  issuedOn: string;
  dueOn: string;
  received: number;
  credited: number;
  balance: number;
  lutNumber: string | null;
  payTo: BankAccount | null;
}) {
  const { currency } = fees;
  return (
    <article className="paper">
      <DocumentTop
        title="Tax invoice"
        number={number}
        parties={fees.parties}
        rows={[
          ["Date", formatDate(issuedOn)],
          ["Due", formatDate(dueOn)],
          ["Original for recipient", ""],
        ]}
      />
      <DocumentParty parties={fees.parties} />
      <FeeTable
        {...fees}
        after={[
          ["Received", `${received > 0 ? "-" : ""}${moneyIn(received, currency)}`],
          ...(credited > 0 ? ([["Credit notes", `-${moneyIn(credited, currency)}`]] as [string, string][]) : []),
        ]}
        extra={["Balance", moneyIn(balance, currency)]}
      />
      <p style={{ marginTop: 16 }}>
        <b>{amountInWords(fees.amounts.total, currency)}</b>
      </p>
      {fees.amounts.tax.treatment === "Export" ? (
        <p className="muted">Supply meant for export{lutNumber ? ` under LUT ${lutNumber}` : " under LUT"} without payment of integrated tax.</p>
      ) : (
        <p className="muted">Tax is not payable on reverse charge.</p>
      )}
      <PayTo payTo={payTo} />
    </article>
  );
}

export const MODE_LABELS: Record<Payment["mode"], string> = { Neft: "NEFT", Rtgs: "RTGS", Upi: "UPI", Cheque: "Cheque", Wire: "Wire" };

/** A receipt for one payment. */
export function ReceiptDocument({ payment, organisation }: { payment: Payment; organisation: DocumentParties["organisation"] }) {
  const parties = { organisation } as DocumentParties;
  return (
    <article className="paper">
      <DocumentTop title="Receipt" number={payment.number} parties={parties} rows={[["Date", formatDate(payment.receivedOn)]]} />
      <p style={{ margin: "20px 0" }}>
        Received with thanks from <b>{payment.companyLegalName}</b> the sum of <b>{moneyIn(payment.amount, payment.currency)}</b> (
        {amountInWords(payment.amount, payment.currency)}) by {MODE_LABELS[payment.mode]}, reference {payment.reference}, against {payment.proformaNumber}.
      </p>
    </article>
  );
}

/** The totals box beside a form or a document: the same figures as the printed one. */
export function Totals({ amounts, discountPercent, currency }: { amounts: QuotationAmounts; discountPercent: number; currency: string }) {
  return (
    <div className="tot">
      {totalRows(amounts, discountPercent, currency).map(([label, value]) => (
        <div key={label}>
          <span className="soft">{label}</span>
          <span className="num">{value}</span>
        </div>
      ))}
      <div className="big">
        <span>Total</span>
        <span className="num">{moneyIn(amounts.total, currency)}</span>
      </div>
    </div>
  );
}
