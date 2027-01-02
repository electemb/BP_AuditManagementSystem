"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Cell } from "@/components/data";
import { MODE_LABELS, ReceiptDocument } from "@/components/documents";
import { Grid, type GridColumn } from "@/components/grid";
import { Overlay, useToast } from "@/components/overlay";
import { Button, PageHead } from "@/components/ui";
import type { Payment, PaymentList, PaymentOptions } from "@/lib/client-types";
import { downloadFile } from "@/lib/download";
import { formatDate, moneyIn } from "@/lib/format";
import { PaymentForm } from "../proformas/billing-forms";
import { CurrencyTotals } from "../proformas/proformas-screen";

const COLUMNS: GridColumn<Payment>[] = [
  { key: "number", label: "Receipt", value: (row) => row.number, render: (row) => <Cell title={row.number} /> },
  {
    key: "client",
    label: "Client",
    value: (row) => `${row.companyName} ${row.facilityName}`,
    render: (row) => <Cell title={row.companyName} sub={row.facilityName} />,
  },
  { key: "receivedOn", label: "Received", value: (row) => row.receivedOn, render: (row) => <span className="num nw">{formatDate(row.receivedOn)}</span> },
  { key: "mode", label: "Mode", value: (row) => MODE_LABELS[row.mode] },
  { key: "reference", label: "UTR or reference", value: (row) => row.reference, render: (row) => <span className="num">{row.reference}</span> },
  {
    key: "against",
    label: "Against",
    value: (row) => row.proformaNumber,
    render: (row) => (
      <Link href={`/proformas/${row.proformaId}`} onClick={(event) => event.stopPropagation()}>
        {row.proformaNumber}
      </Link>
    ),
  },
  { key: "amount", label: "Amount", right: true, value: (row) => row.amount, render: (row) => <b className="strong">{moneyIn(row.amount, row.currency)}</b> },
  { key: "bankAccount", label: "Bank account", value: (row) => row.bankAccount, hidden: true },
  { key: "recordedBy", label: "Recorded by", value: (row) => row.recordedBy ?? "", hidden: true },
  { key: "currency", label: "Currency", value: (row) => row.currency, hidden: true },
];

/** Every payment received, newest first, each with a receipt that can be printed (SRS FR-FIN-02). */
export function PaymentsScreen({ list, options }: { list: PaymentList; options: PaymentOptions | null }) {
  const router = useRouter();
  const toast = useToast();
  const [recording, setRecording] = useState(false);
  const [receipt, setReceipt] = useState<Payment | null>(null);

  async function openAdvice(payment: Payment) {
    const message = await downloadFile(`/payments/${payment.id}/file`, {}, payment.adviceFileName ?? "bank-advice");
    toast(message ?? `${payment.adviceFileName} downloaded`, Boolean(message));
  }

  return (
    <>
      <PageHead
        title="Payments received"
        description="Receipts matched to proformas."
        actions={
          list.canRecord && options ? (
            <Button kind="p" icon="plus" onClick={() => setRecording(true)}>
              Record payment
            </Button>
          ) : null
        }
      />
      <Grid
        name="Payments received"
        rows={list.items}
        rowId={(row) => row.id}
        columns={COLUMNS}
        placeholder="Search receipt, client or UTR"
        filters={[
          { key: "mode", label: "Mode" },
          { key: "currency", label: "Currency" },
        ]}
        onOpen={setReceipt}
        actions={(row) => [
          { label: "View receipt", icon: "eye", onSelect: () => setReceipt(row) },
          { label: "View proforma", icon: "receipt", onSelect: () => router.push(`/proformas/${row.proformaId}`) },
          row.adviceFileName !== null && { label: "Download bank advice", icon: "download", onSelect: () => void openAdvice(row) },
        ]}
        totals={(rows) => <CurrencyTotals rows={rows} columns={[["Total", (row) => row.amount]]} />}
        empty={["indian-rupee", "No payments yet", "A payment is recorded against a proforma when the money arrives."]}
      />
      {recording && options ? (
        <PaymentForm
          options={options}
          onClose={() => setRecording(false)}
          onSaved={(message) => {
            setRecording(false);
            toast(message);
          }}
        />
      ) : null}
      {receipt ? (
        <Overlay
          title={`Receipt ${receipt.number}`}
          size="lg"
          onClose={() => setReceipt(null)}
          footer={
            <>
              <Button onClick={() => setReceipt(null)}>Close</Button>
              <Button kind="p" icon="printer" onClick={() => window.print()}>
                Print or save as PDF
              </Button>
            </>
          }
        >
          <div className="bd">
            <ReceiptDocument payment={receipt} organisation={list.organisation} />
          </div>
        </Overlay>
      ) : null}
    </>
  );
}
