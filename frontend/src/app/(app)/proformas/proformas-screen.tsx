"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Cell, Due, Muted } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { useToast } from "@/components/overlay";
import { Button, PageHead, Panel, Pill } from "@/components/ui";
import type { CreditException, PaymentOptions, ProformaList, ProformaListItem } from "@/lib/client-types";
import { downloadFile } from "@/lib/download";
import { formatDate, moneyIn } from "@/lib/format";
import { ConfirmInvoice } from "../invoices/invoice-forms";
import { CreditForm, PaymentForm } from "./billing-forms";
import { PROFORMA_LABELS } from "./billing-model";

const COLUMNS: GridColumn<ProformaListItem>[] = [
  { key: "number", label: "Proforma", value: (row) => `${row.number} ${row.schemeName}`, render: (row) => <Cell title={row.number} sub={row.schemeName} /> },
  {
    key: "client",
    label: "Client",
    value: (row) => `${row.companyName} ${row.facilityName}`,
    render: (row) => <Cell title={row.companyName} sub={row.facilityName} />,
  },
  { key: "issuedOn", label: "Date", value: (row) => row.issuedOn, render: (row) => <span className="num nw">{formatDate(row.issuedOn)}</span> },
  {
    key: "dueOn",
    label: "Due",
    value: (row) => row.dueOn,
    render: (row) => (row.status === "Paid" ? <span className="num nw">{formatDate(row.dueOn)}</span> : <Due date={row.dueOn} />),
  },
  { key: "advance", label: "Advance", right: true, value: (row) => row.advancePercent, render: (row) => `${row.advancePercent}%` },
  { key: "amount", label: "Amount", right: true, value: (row) => row.amount, render: (row) => moneyIn(row.amount, row.currency) },
  { key: "received", label: "Received", right: true, value: (row) => row.received, render: (row) => moneyIn(row.received, row.currency) },
  {
    key: "status",
    label: "Payment",
    value: (row) => PROFORMA_LABELS[row.status],
    render: (row) => (
      <span className="row" style={{ gap: 6 }}>
        <Pill>{PROFORMA_LABELS[row.status]}</Pill>
        {row.hasCreditException ? <span className="tag">Credit</span> : null}
      </span>
    ),
  },
];

const SEGMENTS = [
  { label: "All" },
  { label: "Unpaid", test: (row: ProformaListItem) => row.status !== "Paid" },
  { label: "Paid", test: (row: ProformaListItem) => row.status === "Paid" },
];

/** The sums of a list, one per currency, because rupees and dollars do not add up. */
export function CurrencyTotals<T extends { currency: string }>({ rows, columns }: { rows: T[]; columns: [label: string, amount: (row: T) => number][] }) {
  const currencies = [...new Set(rows.map((row) => row.currency))].sort();
  if (!currencies.length) return null;
  return (
    <>
      {columns.map(([label, amount]) => (
        <span key={label}>
          <span className="muted">{label}</span>{" "}
          <b className="num">{currencies.map((currency) => moneyIn(rows.filter((row) => row.currency === currency).reduce((sum, row) => sum + amount(row), 0), currency)).join(" and ")}</b>
        </span>
      ))}
    </>
  );
}

type Dialog = { kind: "payment" | "credit"; proformaId?: string } | { kind: "invoice"; proformaId: string; number: string };

/** Advance requests raised from signed agreements, and what has come in against them (SRS FR-FIN-01 to 03). */
export function ProformasScreen({ list, options }: { list: ProformaList; options: PaymentOptions | null }) {
  const router = useRouter();
  const toast = useToast();
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const open = (row: ProformaListItem) => router.push(`/proformas/${row.id}`);
  const saved = (message: string) => {
    setDialog(null);
    toast(message);
  };
  const canRecord = list.canRecord && options !== null;
  const canCredit = list.canApproveCredit && options !== null;

  return (
    <>
      <PageHead
        title="Proforma invoices"
        description="Advance requests raised from signed agreements. An audit cannot be scheduled until the advance is in."
        actions={
          <>
            {canCredit ? (
              <Button icon="badge-check" onClick={() => setDialog({ kind: "credit" })}>
                Credit exception
              </Button>
            ) : null}
            {canRecord ? (
              <Button kind="p" icon="plus" onClick={() => setDialog({ kind: "payment" })}>
                Record payment
              </Button>
            ) : null}
          </>
        }
      />
      <Grid
        name="Proforma invoices"
        rows={list.items}
        rowId={(row) => row.id}
        columns={COLUMNS}
        placeholder="Search number or client"
        segments={SEGMENTS}
        filters={[{ key: "status", label: "Payment" }]}
        onOpen={open}
        actions={(row) => [
          { label: "View proforma", icon: "eye", onSelect: () => open(row) },
          canRecord && row.status !== "Paid" && { label: "Record payment", icon: "indian-rupee", onSelect: () => setDialog({ kind: "payment", proformaId: row.id }) },
          row.invoiceId !== null && { label: "View tax invoice", icon: "receipt-indian-rupee", onSelect: () => router.push(`/invoices/${row.invoiceId}`) },
          list.canRecord && row.readyToInvoice && { label: "Create tax invoice", icon: "receipt-indian-rupee", onSelect: () => setDialog({ kind: "invoice", proformaId: row.id, number: row.number }) },
          canCredit &&
            row.status !== "Paid" &&
            !row.hasCreditException && { label: "Approve credit exception", icon: "badge-check", onSelect: () => setDialog({ kind: "credit", proformaId: row.id }) },
        ]}
        totals={(rows) => (
          <CurrencyTotals
            rows={rows}
            columns={[
              ["Amount", (row) => row.amount],
              ["Received", (row) => row.received],
            ]}
          />
        )}
        empty={["receipt", "No proformas yet", "A proforma is raised when a client signs the agreement."]}
      />
      {list.creditExceptions.length ? <CreditExceptions items={list.creditExceptions} /> : null}
      {dialog?.kind === "payment" && options ? <PaymentForm options={options} proformaId={dialog.proformaId} onClose={() => setDialog(null)} onSaved={saved} /> : null}
      {dialog?.kind === "invoice" ? <ConfirmInvoice proformaId={dialog.proformaId} proformaNumber={dialog.number} onClose={() => setDialog(null)} /> : null}
      {dialog?.kind === "credit" && options ? <CreditForm options={options} proformaId={dialog.proformaId} onClose={() => setDialog(null)} onSaved={saved} /> : null}
    </>
  );
}

function CreditExceptions({ items }: { items: CreditException[] }) {
  const toast = useToast();
  async function openFile(item: CreditException) {
    const message = await downloadFile(`/proformas/${item.proformaId}/credit-file`, {}, item.fileName ?? "credit-exception");
    toast(message ?? `${item.fileName} downloaded`, Boolean(message));
  }

  return (
    <div style={{ marginTop: 16 }}>
      <Panel title="Credit exceptions" raw>
        <div className="tw">
          <table className="g cards">
            <thead>
              <tr>
                <th>Proforma</th>
                <th className="r">Amount</th>
                <th>Reason</th>
                <th>Pay by</th>
                <th>Approved by</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              {items.map((item) => (
                <tr key={item.id}>
                  <td data-l="Proforma">
                    <Link href={`/proformas/${item.proformaId}`}>
                      <Cell title={item.proformaNumber} sub={item.companyName} />
                    </Link>
                  </td>
                  <td data-l="Amount" className="r num">
                    {moneyIn(item.amount, item.currency)}
                  </td>
                  <td data-l="Reason">
                    {item.reason}
                    {item.fileName ? (
                      <>
                        {" "}
                        <button type="button" className="lk" onClick={() => void openFile(item)}>
                          {item.fileName}
                        </button>
                      </>
                    ) : null}
                  </td>
                  <td data-l="Pay by">{item.status === "Paid" ? <span className="num nw">{formatDate(item.payBy)}</span> : <Due date={item.payBy} />}</td>
                  <td data-l="Approved by">{item.approvedBy ?? <Muted>Not known</Muted>}</td>
                  <td data-l="Status">
                    <Pill>{item.status}</Pill>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Panel>
    </div>
  );
}
