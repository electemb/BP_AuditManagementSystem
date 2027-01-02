"use client";

import { useRouter } from "next/navigation";
import { Cell } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { PageHead, Pill, Who } from "@/components/ui";
import { formatDate, plural } from "@/lib/format";
import type { ReviewLine, ReviewList } from "@/lib/scheduling-types";
import { visitPill } from "../visits/visit-model";
import { VisitPill } from "../visits/visit-parts";
import { REVIEW_LABELS } from "./review-model";

const SEGMENTS = [
  { label: "All" },
  { label: "To review", test: (row: ReviewLine) => row.status === "InReview" },
  { label: "Returned", test: (row: ReviewLine) => row.status === "Returned" },
  { label: "Approved", test: (row: ReviewLine) => row.status === "Approved" },
];

const flagged = (row: ReviewLine) => row.visit === "Outside" || row.visit === "Manual";

function columnsFor(radius: number): GridColumn<ReviewLine>[] {
  return [
    { key: "audit", label: "Audit", value: (row) => `${row.number} ${row.companyName}`, render: (row) => <div className="nw"><Cell title={row.number} sub={row.companyName} /></div> },
    { key: "facility", label: "Facility", value: (row) => row.facilityName, hidden: true },
    { key: "scheme", label: "Scheme", value: (row) => row.schemeName },
    { key: "auditor", label: "Auditor", value: (row) => row.auditorName, render: (row) => <Who name={row.auditorName} /> },
    { key: "sent", label: "Sent", value: (row) => row.sentAt, render: (row) => <span className="num nw">{formatDate(row.sentAt)}</span> },
    { key: "reviewer", label: "Reviewer", value: (row) => row.reviewerName },
    {
      key: "flags",
      label: "Flags",
      noSort: true,
      value: (row) => (flagged(row) ? visitPill(row.visit, radius)[0] : ""),
      render: (row) => (flagged(row) ? <VisitPill state={row.visit} radius={radius} /> : <span className="muted">None</span>),
    },
    { key: "returned", label: "Returned", right: true, value: (row) => row.timesReturned, render: (row) => <span className="nw">{plural(row.timesReturned, "time")}</span> },
    { key: "status", label: "Status", value: (row) => REVIEW_LABELS[row.status], render: (row) => <Pill>{REVIEW_LABELS[row.status]}</Pill> },
  ];
}

/** Audits sent for the check that comes before portal submission (SRS FR-REV-01 to 03). */
export function ReviewsScreen({ list }: { list: ReviewList }) {
  const router = useRouter();
  const open = (row: ReviewLine) => router.push(`/audits/${row.auditId}?tab=review`);
  return (
    <>
      <PageHead title="Internal review" description="A second pair of eyes before anything is submitted on the portal." />
      <Grid
        name="Internal reviews"
        rows={list.items}
        rowId={(row) => row.auditId}
        columns={columnsFor(list.radiusMetres)}
        placeholder="Search audit, client or auditor"
        sort={["sent", -1]}
        segments={SEGMENTS}
        filters={[
          { key: "reviewer", label: "Reviewer" },
          { key: "scheme", label: "Scheme" },
        ]}
        onOpen={open}
        actions={(row) => [{ label: "View review", icon: "eye", onSelect: () => open(row) }]}
        empty={["clipboard-check", "Nothing sent for review yet", "The auditor sends an audit after fieldwork, before portal submission."]}
      />
    </>
  );
}
