"use client";

import Link from "next/link";
import { useState } from "react";
import { Due } from "@/components/data";
import { MODE_LABELS, ProformaDocument } from "@/components/documents";
import { useToast } from "@/components/overlay";
import { Button, DescriptionList, Note, PageHead, Panel, Pill } from "@/components/ui";
import type { PaymentOptions, Proforma } from "@/lib/client-types";
import { downloadFile } from "@/lib/download";
import { formatDate, moneyIn } from "@/lib/format";
import { ConfirmInvoice } from "../../invoices/invoice-forms";
import { AdvanceForm, CreditForm, PaymentForm } from "../billing-forms";
import { PROFORMA_LABELS } from "../billing-model";

/** One proforma: the document, what has been received against it and whether the audit may be scheduled. */
export function ProformaScreen({ proforma, options }: { proforma: Proforma; options: PaymentOptions | null }) {
  const toast = useToast();
  const [dialog, setDialog] = useState<"payment" | "credit" | "advance" | "invoice" | null>(null);
  const { summary, can, creditException: credit } = proforma;
  const { currency } = summary;
  const saved = (message: string) => {
    setDialog(null);
    toast(message);
  };

  async function openCreditFile() {
    const message = await downloadFile(`/proformas/${summary.id}/credit-file`, {}, credit?.fileName ?? "credit-exception");
    toast(message ?? `${credit?.fileName} downloaded`, Boolean(message));
  }

  return (
    <>
      <PageHead
        title={summary.number}
        crumbs={[["Proforma invoices", "/proformas"]]}
        description={
          <>
            <Link href={`/companies/${summary.companyId}`}>{proforma.companyLegalName}</Link> <Pill>{PROFORMA_LABELS[summary.status]}</Pill>
          </>
        }
        actions={
          <>
            <Button icon="printer" onClick={() => window.print()}>
              Print or save as PDF
            </Button>
            {can.editAdvance ? (
              <Button icon="pencil" onClick={() => setDialog("advance")}>
                Edit advance
              </Button>
            ) : null}
            {can.approveCredit && options ? (
              <Button icon="badge-check" onClick={() => setDialog("credit")}>
                Credit exception
              </Button>
            ) : null}
            {can.createInvoice ? (
              <Button icon="receipt-indian-rupee" onClick={() => setDialog("invoice")}>
                Create tax invoice
              </Button>
            ) : null}
            {can.recordPayment && options ? (
              <Button kind="p" onClick={() => setDialog("payment")}>
                Record payment
              </Button>
            ) : null}
          </>
        }
      />
      <div className="fl">
        <ProformaDocument
          number={summary.number}
          issuedOn={summary.issuedOn}
          dueOn={summary.dueOn}
          advancePercent={summary.advancePercent}
          advanceAmount={summary.amount}
          payTo={proforma.payTo}
          parties={proforma.document}
          lines={proforma.lines}
          amounts={proforma.amounts}
          discountPercent={proforma.discountPercent}
          currency={currency}
        />
        <aside className="stack">
          {proforma.clearance === "AdvanceReceived" ? (
            <Note kind="ok">The advance is received. The audit can be scheduled.</Note>
          ) : proforma.clearance === "CreditException" ? (
            <Note kind="ok" icon="badge-check">
              A credit exception is approved. The audit can be scheduled before the advance is paid.
            </Note>
          ) : (
            <Note kind="warn">The audit cannot be scheduled until the advance is received, or Finance approves a credit exception.</Note>
          )}
          {proforma.payTo ? null : <Note kind="warn">No {currency} bank account is set up, so this proforma prints without bank details. An Admin adds one in Organisation settings.</Note>}
          <Panel title="Payment">
            <div className="tot">
              <div>
                <span className="soft">Advance</span>
                <span className="num">{moneyIn(summary.amount, currency)}</span>
              </div>
              <div>
                <span className="soft">Received</span>
                <span className="num">{moneyIn(summary.received, currency)}</span>
              </div>
              <div className="big">
                <span>Due</span>
                <span className="num">{moneyIn(proforma.advanceDue, currency)}</span>
              </div>
            </div>
            <div className="bar" style={{ marginTop: 14 }} role="img" aria-label={`${moneyIn(summary.received, currency)} of ${moneyIn(summary.amount, currency)} received`}>
              <i style={{ width: `${summary.amount > 0 ? Math.min(100, (summary.received / summary.amount) * 100) : 100}%` }} />
            </div>
            {proforma.advanceDue === 0 && proforma.outstanding > 0 ? (
              <p className="muted small" style={{ marginTop: 12 }}>
                {moneyIn(proforma.outstanding, currency)} of the fee is still to come after the advance.
              </p>
            ) : null}
          </Panel>
          <Panel title="Receipts">
            {proforma.payments.length ? (
              proforma.payments.map((payment) => (
                <div key={payment.id} className="row" style={{ minHeight: 44 }}>
                  <span className="cell sp">
                    <b>{payment.number}</b>
                    <small>
                      {MODE_LABELS[payment.mode]}, {formatDate(payment.receivedOn)}
                    </small>
                  </span>
                  <b className="num">{moneyIn(payment.amount, payment.currency)}</b>
                </div>
              ))
            ) : (
              <p className="muted">Nothing received yet.</p>
            )}
          </Panel>
          {credit ? (
            <Panel title="Credit exception">
              <DescriptionList
                one
                items={[
                  ["Amount", moneyIn(credit.amount, credit.currency)],
                  ["Pay by", credit.status === "Paid" ? formatDate(credit.payBy) : <Due key="due" date={credit.payBy} />],
                  ["Reason", credit.reason],
                  ["Approved by", `${credit.approvedBy ?? "Not known"}, ${formatDate(credit.approvedOn)}`],
                  ...(credit.fileName
                    ? ([
                        [
                          "Document",
                          <button key="file" type="button" className="lk" onClick={() => void openCreditFile()}>
                            {credit.fileName}
                          </button>,
                        ],
                      ] as [string, React.ReactNode][])
                    : []),
                ]}
              />
            </Panel>
          ) : null}
          <Panel title="Linked records">
            <DescriptionList
              one
              items={[
                ["Tax invoice", summary.invoiceId ? <Link key="invoice" href={`/invoices/${summary.invoiceId}`}>{summary.invoiceNumber}</Link> : "Not created"],
                ["Audit", "Not created"],
                ["Quotation", <Link key="quotation" href={`/quotations/${proforma.links.quotationId}`}>{proforma.links.quotationNumber}</Link>],
                ["Agreement", <Link key="agreement" href={`/agreements/${proforma.links.agreementId}`}>{proforma.links.agreementNumber}</Link>],
              ]}
            />
          </Panel>
        </aside>
      </div>
      {dialog === "payment" && options ? <PaymentForm options={options} proformaId={summary.id} onClose={() => setDialog(null)} onSaved={saved} /> : null}
      {dialog === "credit" && options ? <CreditForm options={options} proformaId={summary.id} onClose={() => setDialog(null)} onSaved={saved} /> : null}
      {dialog === "invoice" ? <ConfirmInvoice proformaId={summary.id} proformaNumber={summary.number} onClose={() => setDialog(null)} /> : null}
      {dialog === "advance" ? <AdvanceForm proforma={summary} total={proforma.amounts.total} onClose={() => setDialog(null)} onSaved={saved} /> : null}
    </>
  );
}
