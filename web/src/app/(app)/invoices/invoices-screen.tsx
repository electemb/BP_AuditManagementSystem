"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Cell, Muted } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { useToast } from "@/components/overlay";
import { Button, PageHead, Panel, Pill } from "@/components/ui";
import type { CreditNote, InvoiceList, InvoiceListItem, PaymentOptions } from "@/lib/client-types";
import { formatDate, moneyIn } from "@/lib/format";
import { PaymentForm } from "../proformas/billing-forms";
import { CurrencyTotals } from "../proformas/proformas-screen";
import { CreateInvoiceForm, CreditNoteForm } from "./invoice-forms";
import { GST_LABELS, INVOICE_LABELS, REASON_LABELS } from "./invoice-model";

const COLUMNS: GridColumn<InvoiceListItem>[] = [
  { key: "number", label: "Invoice", value: (row) => `${row.number} ${row.schemeName}`, render: (row) => <Cell title={row.number} sub={row.schemeName} /> },
  {
    key: "client",
    label: "Client",
    value: (row) => `${row.companyName} ${row.facilityName}`,
    render: (row) => <Cell title={row.companyName} sub={row.facilityName} />,
  },
  { key: "issuedOn", label: "Date", value: (row) => row.issuedOn, render: (row) => <span className="num nw">{formatDate(row.issuedOn)}</span> },
  { key: "gst", label: "GST", value: (row) => GST_LABELS[row.taxTreatment] },
  { key: "tax", label: "Tax", right: true, value: (row) => row.taxAmount, render: (row) => moneyIn(row.taxAmount, row.currency) },
  { key: "total", label: "Total", right: true, value: (row) => row.total, render: (row) => moneyIn(row.total, row.currency) },
  { key: "balance", label: "Balance", right: true, value: (row) => row.balance, render: (row) => moneyIn(row.balance, row.currency) },
  { key: "status", label: "Payment", value: (row) => INVOICE_LABELS[row.status], render: (row) => <Pill>{INVOICE_LABELS[row.status]}</Pill> },
  { key: "currency", label: "Currency", value: (row) => row.currency, hidden: true },
];

const SEGMENTS = [
  { label: "All" },
  { label: "Balance due", test: (row: InvoiceListItem) => row.balance > 0 },
  { label: "Overdue", test: (row: InvoiceListItem) => row.status === "Overdue" },
];

type Dialog = { kind: "create" } | { kind: "payment" | "credit"; invoice: InvoiceListItem };

/** GST tax invoices raised from proformas, and the credit notes against them (SRS FR-FIN-04 and 05). */
export function InvoicesScreen({ list, options }: { list: InvoiceList; options: PaymentOptions | null }) {
  const router = useRouter();
  const toast = useToast();
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const open = (row: InvoiceListItem) => router.push(`/invoices/${row.id}`);
  const saved = (message: string) => {
    setDialog(null);
    toast(message);
  };
  const credited = (id: string) => list.creditNotes.filter((note) => note.invoiceId === id).reduce((sum, note) => sum + note.amount, 0);

  return (
    <>
      <PageHead
        title="Tax invoices"
        description="GST invoices, with CGST and SGST or IGST set by place of supply."
        actions={
          list.canCreate ? (
            <Button kind="p" icon="plus" onClick={() => setDialog({ kind: "create" })}>
              Create from proforma
            </Button>
          ) : null
        }
      />
      <Grid
        name="Tax invoices"
        rows={list.items}
        rowId={(row) => row.id}
        columns={COLUMNS}
        placeholder="Search number or client"
        segments={SEGMENTS}
        filters={[
          { key: "status", label: "Payment" },
          { key: "currency", label: "Currency" },
        ]}
        onOpen={open}
        actions={(row) => [
          { label: "View invoice", icon: "eye", onSelect: () => open(row) },
          options !== null && row.balance > 0 && { label: "Record payment", icon: "indian-rupee", onSelect: () => setDialog({ kind: "payment", invoice: row }) },
          list.canChange && credited(row.id) < row.total && { label: "Create credit note", icon: "undo-2", onSelect: () => setDialog({ kind: "credit", invoice: row }) },
        ]}
        totals={(rows) => (
          <CurrencyTotals
            rows={rows}
            columns={[
              ["Total", (row) => row.total],
              ["Balance", (row) => row.balance],
            ]}
          />
        )}
        empty={["receipt-indian-rupee", "No tax invoices yet", "A tax invoice is created from a proforma once the advance is in or a credit exception is approved."]}
      />
      {list.creditNotes.length ? <CreditNotes items={list.creditNotes} /> : null}
      {dialog?.kind === "create" ? <CreateInvoiceForm candidates={list.candidates} onClose={() => setDialog(null)} /> : null}
      {dialog?.kind === "payment" && options ? <PaymentForm options={options} proformaId={dialog.invoice.proformaId} onClose={() => setDialog(null)} onSaved={saved} /> : null}
      {dialog?.kind === "credit" ? (
        <CreditNoteForm
          invoice={{ ...dialog.invoice, creditLimit: dialog.invoice.total - credited(dialog.invoice.id) }}
          today={options?.today}
          onClose={() => setDialog(null)}
          onSaved={saved}
        />
      ) : null}
    </>
  );
}

function CreditNotes({ items }: { items: CreditNote[] }) {
  return (
    <div style={{ marginTop: 16 }}>
      <Panel title="Credit notes" raw>
        <div className="tw">
          <table className="g cards">
            <thead>
              <tr>
                <th>Credit note</th>
                <th>Invoice</th>
                <th>Date</th>
                <th>Reason</th>
                <th className="r">Amount</th>
                <th>Created by</th>
              </tr>
            </thead>
            <tbody>
              {items.map((note) => (
                <tr key={note.id}>
                  <td data-l="Credit note">
                    <Cell title={note.number} sub={note.companyName} />
                  </td>
                  <td data-l="Invoice">
                    <Link href={`/invoices/${note.invoiceId}`}>{note.invoiceNumber}</Link>
                  </td>
                  <td data-l="Date" className="num nw">
                    {formatDate(note.issuedOn)}
                  </td>
                  <td data-l="Reason">
                    <Cell title={REASON_LABELS[note.reason]} sub={note.notes} />
                  </td>
                  <td data-l="Amount" className="r num">
                    {moneyIn(note.amount, note.currency)}
                  </td>
                  <td data-l="Created by">{note.createdBy ?? <Muted>Not known</Muted>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Panel>
    </div>
  );
}
