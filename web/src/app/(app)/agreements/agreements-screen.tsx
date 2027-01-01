"use client";

import { useRouter } from "next/navigation";
import { Cell, Muted } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { PageHead, Pill } from "@/components/ui";
import type { AgreementListItem } from "@/lib/client-types";
import { formatDate, moneyIn } from "@/lib/format";
import { AGREEMENT_LABELS } from "../quotations/quotation-model";

const COLUMNS: GridColumn<AgreementListItem>[] = [
  {
    key: "number",
    label: "Agreement",
    value: (row) => `${row.number} ${row.quotationNumber}`,
    render: (row) => <Cell title={row.number} sub={row.quotationNumber} />,
  },
  {
    key: "client",
    label: "Client",
    value: (row) => `${row.companyName} ${row.facilityName}`,
    render: (row) => <Cell title={row.companyName} sub={row.facilityName} />,
  },
  { key: "scheme", label: "Scheme", value: (row) => row.schemeName },
  { key: "value", label: "Value", right: true, value: (row) => row.value, render: (row) => <b className="strong">{moneyIn(row.value, row.currency)}</b> },
  {
    key: "signedOn",
    label: "Signed on",
    value: (row) => row.signedOn ?? "",
    render: (row) => (row.signedOn ? <span className="num nw">{formatDate(row.signedOn)}</span> : <Muted>Not yet</Muted>),
  },
  { key: "status", label: "Status", value: (row) => AGREEMENT_LABELS[row.status], render: (row) => <Pill>{AGREEMENT_LABELS[row.status]}</Pill> },
];

const SEGMENTS = [
  { label: "All" },
  { label: "Awaiting client", test: (row: AgreementListItem) => row.status === "AwaitingClient" },
  { label: "Signed", test: (row: AgreementListItem) => row.status === "Signed" },
];

export function AgreementsScreen({ agreements }: { agreements: AgreementListItem[] }) {
  const router = useRouter();
  const open = (row: AgreementListItem) => router.push(`/agreements/${row.id}`);
  return (
    <>
      <PageHead title="Agreements" description="Signed offers. Each one is locked and starts an audit." />
      <Grid
        name="Agreements"
        rows={agreements}
        rowId={(row) => row.id}
        columns={COLUMNS}
        placeholder="Search agreement or client"
        segments={SEGMENTS}
        filters={[{ key: "scheme", label: "Scheme" }]}
        onOpen={open}
        actions={(row) => [
          { label: "View agreement", icon: "eye", onSelect: () => open(row) },
          { label: "View quotation", icon: "file-text", onSelect: () => router.push(`/quotations/${row.quotationId}`) },
        ]}
        empty={["file-signature", "No agreements yet", "An agreement is made when a client accepts a quotation."]}
      />
    </>
  );
}
