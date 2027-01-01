"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { Cell, Due } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { ConfirmBox, useToast } from "@/components/overlay";
import { LinkButton, PageHead, Pill } from "@/components/ui";
import type { QuotationListItem } from "@/lib/client-types";
import { formatDate, moneyIn } from "@/lib/format";
import { deleteQuotation } from "./actions";
import { STATUSES } from "./quotation-model";

const withClient = (row: QuotationListItem) => row.status === "Sent" || row.status === "Negotiation";

const COLUMNS: GridColumn<QuotationListItem>[] = [
  { key: "number", label: "Quotation", value: (row) => row.number, render: (row) => <Cell title={row.number} sub={`Revision ${row.revision}`} /> },
  {
    key: "client",
    label: "Client",
    value: (row) => `${row.companyName} ${row.facilityName}`,
    render: (row) => <Cell title={row.companyName} sub={row.facilityName} />,
  },
  { key: "scheme", label: "Scheme", value: (row) => row.schemeName },
  { key: "quotedOn", label: "Date", value: (row) => row.quotedOn, render: (row) => <span className="num nw">{formatDate(row.quotedOn)}</span> },
  {
    key: "validUntil",
    label: "Valid until",
    value: (row) => row.validUntil,
    render: (row) => (withClient(row) ? <Due date={row.validUntil} /> : <span className="num nw">{formatDate(row.validUntil)}</span>),
  },
  {
    key: "discount",
    label: "Discount",
    right: true,
    value: (row) => row.discountPercent,
    render: (row) => (row.discountPercent ? `${row.discountPercent}%` : <span className="muted">None</span>),
  },
  { key: "total", label: "Total", right: true, value: (row) => row.total, render: (row) => <b className="strong">{moneyIn(row.total, row.currency)}</b> },
  { key: "status", label: "Status", value: (row) => row.status, render: (row) => <Pill>{row.status}</Pill> },
  { key: "owner", label: "Owner", value: (row) => row.ownerName ?? "", hidden: true },
  { key: "currency", label: "Currency", value: (row) => row.currency, hidden: true },
];

const SEGMENTS = [{ label: "All" }, ...STATUSES.map((status) => ({ label: status, test: (row: QuotationListItem) => row.status === status }))];

export function QuotationsScreen({ quotations, rights }: { quotations: QuotationListItem[]; rights: { create: boolean; update: boolean; remove: boolean } }) {
  const router = useRouter();
  const toast = useToast();
  const [deleting, setDeleting] = useState<QuotationListItem | null>(null);
  const open = (row: QuotationListItem) => router.push(`/quotations/${row.id}`);
  return (
    <>
      <PageHead
        title="Quotations"
        description="Priced from the rate card for each scheme. Available after a Go decision."
        actions={
          rights.create ? (
            <LinkButton kind="p" icon="plus" href="/quotations/new">
              New quotation
            </LinkButton>
          ) : null
        }
      />
      <Grid
        name="Quotations"
        rows={quotations}
        rowId={(row) => row.id}
        columns={COLUMNS}
        placeholder="Search quotation or client"
        segments={SEGMENTS}
        filters={[
          { key: "scheme", label: "Scheme" },
          { key: "owner", label: "Owner" },
          { key: "currency", label: "Currency" },
        ]}
        onOpen={open}
        actions={(row) => [
          { label: "View quotation", icon: "eye", onSelect: () => open(row) },
          rights.update && row.status === "Draft" && { label: "Edit", icon: "pencil", onSelect: () => router.push(`/quotations/${row.id}/edit`) },
          rights.update && row.status === "Draft" && { label: "Send to client", icon: "send", onSelect: () => router.push(`/quotations/${row.id}?send=1`) },
          rights.update &&
            (withClient(row) || row.status === "Expired") && {
              label: "Create new revision",
              icon: "copy-plus",
              onSelect: () => router.push(`/quotations/${row.id}/edit?revision=1`),
            },
          rights.remove && row.status === "Draft" && { label: "Delete draft", icon: "trash-2", danger: true, onSelect: () => setDeleting(row) },
        ]}
        empty={["file-text", "No quotations yet", "A quotation can be made once client research ends in Go."]}
      />
      {deleting ? (
        <ConfirmBox
          title={`Delete ${deleting.number}?`}
          description="This draft has not been sent to the client. Deleting it cannot be undone."
          confirmLabel="Delete draft"
          danger
          onClose={() => setDeleting(null)}
          onConfirm={async () => {
            const result = await deleteQuotation(deleting.id, deleting.enrollmentId, deleting.number);
            toast(result.ok ? result.message : result.error, !result.ok);
          }}
        />
      ) : null}
    </>
  );
}
