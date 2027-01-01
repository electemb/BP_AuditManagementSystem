"use client";

import { useRouter } from "next/navigation";
import { Cell, Due } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { LinkButton, PageHead, Pill, Who } from "@/components/ui";
import { formatDate, money } from "@/lib/format";
import type { OfferLine, OfferList, OfferStatus } from "@/lib/scheduling-types";
import { useOfferDialogs } from "../allocation/allocation-dialogs";

const STATUSES: OfferStatus[] = ["Offered", "Accepted", "Declined", "Expired", "Withdrawn"];
const SEGMENTS = [{ label: "All" }, ...STATUSES.map((status) => ({ label: status, test: (row: OfferLine) => row.status === status }))];

const COLUMNS: GridColumn<OfferLine>[] = [
  { key: "auditor", label: "Auditor", value: (row) => row.auditorName, render: (row) => <Who name={row.auditorName} sub={row.employment} /> },
  { key: "audit", label: "Audit", value: (row) => `${row.auditNumber} ${row.companyName}`, render: (row) => <Cell title={row.auditNumber} sub={row.companyName} /> },
  { key: "facility", label: "Facility", value: (row) => row.facilityName, hidden: true },
  { key: "scheme", label: "Scheme", value: (row) => row.schemeName, hidden: true },
  { key: "sent", label: "Sent", value: (row) => row.sentOn, render: (row) => <span className="num nw">{formatDate(row.sentOn)}</span> },
  {
    key: "replyBy",
    label: "Reply by",
    value: (row) => row.expiresAt,
    render: (row) => (row.status === "Offered" ? <Due date={row.expiresAt.slice(0, 10)} /> : <span className="num nw">{formatDate(row.expiresAt)}</span>),
  },
  { key: "fee", label: "Fee", right: true, value: (row) => row.fee, render: (row) => (row.fee ? <span className="num">{money(row.fee)}</span> : <span className="muted">Employee</span>) },
  { key: "sentBy", label: "Sent by", value: (row) => row.sentBy.join(", "), hidden: true },
  { key: "type", label: "Auditor type", value: (row) => row.employment, hidden: true },
  { key: "reason", label: "Reason", value: (row) => row.reason ?? "", render: (row) => row.reason ?? <span className="muted">None</span> },
  { key: "status", label: "Status", value: (row) => row.status, render: (row) => <Pill>{row.status}</Pill> },
];

/** Every offer made to an auditor, and what came of it (SRS FR-SCH-07). */
export function OffersScreen({ list }: { list: OfferList }) {
  const router = useRouter();
  const offerDialogs = useOfferDialogs();
  const allocation = (row: OfferLine) => router.push(`/allocation/${row.auditId}`);
  const waiting = (row: OfferLine) => list.canUpdate && row.status === "Offered";

  return (
    <>
      <PageHead
        title="Offers"
        description="Requests sent to auditors and their replies."
        actions={
          list.canCreate ? (
            <LinkButton kind="p" href="/allocation">
              Allocate auditors
            </LinkButton>
          ) : null
        }
      />
      <Grid
        name="Offers"
        rows={list.items}
        rowId={(row) => row.id}
        columns={COLUMNS}
        placeholder="Search auditor, audit or client"
        sort={["sent", -1]}
        segments={SEGMENTS}
        filters={[{ key: "type", label: "Auditor type" }]}
        onOpen={allocation}
        actions={(row) => [
          { label: "View audit", icon: "eye", onSelect: () => allocation(row) },
          waiting(row) && { label: "Send reminder", icon: "bell", onSelect: () => offerDialogs.remind(row) },
          // Until auditors can sign in and answer for themselves.
          waiting(row) && { label: "Record reply", icon: "check", onSelect: () => offerDialogs.reply(row) },
          waiting(row) && { label: "Withdraw offer", icon: "undo-2", danger: true, onSelect: () => offerDialogs.withdraw(row) },
          list.canCreate && (row.status === "Declined" || row.status === "Expired") && row.auditOpen && { label: "Offer to someone else", icon: "user-search", onSelect: () => allocation(row) },
          list.canUpdate && row.status === "Accepted" && !row.auditOpen && { label: "Remove auditor", icon: "user-x", danger: true, onSelect: () => offerDialogs.remove(row) },
        ]}
        empty={["send", "No offers yet", "Offers appear here once an audit is offered to an auditor."]}
      />
      {offerDialogs.element}
    </>
  );
}
