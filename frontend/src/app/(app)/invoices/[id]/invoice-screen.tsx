"use client";

import Link from "next/link";
import { useState } from "react";
import { InvoiceDocument, MODE_LABELS } from "@/components/documents";
import { ConfirmBox, useToast } from "@/components/overlay";
import { Button, DescriptionList, Note, PageHead, Panel, Pill } from "@/components/ui";
import type { Invoice, PaymentOptions } from "@/lib/client-types";
import { formatDate, moneyIn } from "@/lib/format";
import { PaymentForm } from "../../proformas/billing-forms";
import { markRegistered } from "../actions";
import { CreditNoteForm } from "../invoice-forms";
import { INVOICE_LABELS, REASON_LABELS } from "../invoice-model";

/** One tax invoice: the document, what has been received and credited, and its e-invoice registration. */
export function InvoiceScreen({ invoice, options }: { invoice: Invoice; options: PaymentOptions | null }) {
  const toast = useToast();
  const [dialog, setDialog] = useState<"payment" | "credit" | "irn" | null>(null);
  const { summary, can } = invoice;
  const { currency } = summary;
  const saved = (message: string) => {
    setDialog(null);
    toast(message);
  };

  return (
    <>
      <PageHead
        title={summary.number}
        crumbs={[["Tax invoices", "/invoices"]]}
        description={
          <>
            <Link href={`/companies/${summary.companyId}`}>{invoice.companyLegalName}</Link> <Pill>{INVOICE_LABELS[summary.status]}</Pill>
          </>
        }
        actions={
          <>
            <Button icon="printer" onClick={() => window.print()}>
              Print or save as PDF
            </Button>
            {can.creditNote ? (
              <Button icon="undo-2" onClick={() => setDialog("credit")}>
                Credit note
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
        <InvoiceDocument
          number={summary.number}
          issuedOn={summary.issuedOn}
          dueOn={summary.dueOn}
          received={invoice.received}
          credited={invoice.credited}
          balance={summary.balance}
          lutNumber={invoice.lutNumber}
          payTo={invoice.payTo}
          parties={invoice.document}
          lines={invoice.lines}
          amounts={invoice.amounts}
          discountPercent={invoice.discountPercent}
          currency={currency}
        />
        <aside className="stack">
          {invoice.refundDue > 0 ? (
            <Note kind="warn">
              {moneyIn(invoice.refundDue, currency)} is owed back to the client, because the receipts and credit notes come to more than the invoice.
            </Note>
          ) : null}
          {invoice.irn === "NotApplicable" ? null : (
            <Panel title="E-invoice (IRN)">
              <div className="row" style={{ justifyContent: "space-between", gap: 12 }}>
                <Pill tone={invoice.irn === "Registered" ? "ok" : "warn"}>{invoice.irn === "Registered" ? "Confirmed" : "Pending"}</Pill>
                {can.registerIrn ? (
                  <Button small onClick={() => setDialog("irn")}>
                    Register invoice
                  </Button>
                ) : null}
              </div>
              <p className="muted small" style={{ marginTop: 12 }}>
                {invoice.irn === "Registered"
                  ? "This invoice is marked as registered on the e-invoice portal."
                  : "Register this invoice on the e-invoice portal, then mark it here."}
              </p>
            </Panel>
          )}
          <Panel title="Receipts applied">
            {invoice.payments.length ? (
              invoice.payments.map((payment) => (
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
          {invoice.creditNotes.length ? (
            <Panel title="Credit notes">
              {invoice.creditNotes.map((note) => (
                <div key={note.id} className="row" style={{ minHeight: 44 }}>
                  <span className="cell sp">
                    <b>{note.number}</b>
                    <small>
                      {REASON_LABELS[note.reason]}, {formatDate(note.issuedOn)}
                    </small>
                  </span>
                  <b className="num">-{moneyIn(note.amount, note.currency)}</b>
                </div>
              ))}
            </Panel>
          ) : null}
          <Panel title="Linked records">
            <DescriptionList
              one
              items={[
                ["Proforma", <Link key="proforma" href={`/proformas/${invoice.links.proformaId}`}>{invoice.links.proformaNumber}</Link>],
                ["Quotation", <Link key="quotation" href={`/quotations/${invoice.links.quotationId}`}>{invoice.links.quotationNumber}</Link>],
                ["Audit", "Not created"],
              ]}
            />
          </Panel>
        </aside>
      </div>
      {dialog === "payment" && options ? <PaymentForm options={options} proformaId={summary.proformaId} onClose={() => setDialog(null)} onSaved={saved} /> : null}
      {dialog === "credit" ? (
        <CreditNoteForm invoice={{ ...summary, creditLimit: invoice.creditLimit }} today={options?.today} onClose={() => setDialog(null)} onSaved={saved} />
      ) : null}
      {dialog === "irn" ? (
        <ConfirmBox
          title="Mark as registered?"
          description={`This records that ${summary.number} has been registered on the e-invoice portal. It cannot be undone here.`}
          confirmLabel="Mark as registered"
          onClose={() => setDialog(null)}
          onConfirm={async () => {
            const result = await markRegistered(summary.id);
            setDialog(null);
            toast(result.ok ? result.message : result.error, !result.ok);
          }}
        />
      ) : null}
    </>
  );
}
