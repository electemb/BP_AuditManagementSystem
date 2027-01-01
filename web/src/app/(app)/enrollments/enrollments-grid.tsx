"use client";

import { useRouter } from "next/navigation";
import { Cell, Muted } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { Pill, Who } from "@/components/ui";
import type { ClientRights, EnrollmentListItem } from "@/lib/client-types";
import { formatDate } from "@/lib/format";
import { SOURCE_LABELS, STATUS_LABELS } from "./application-model";
import { useEnrollmentMoves, type EnrollmentDialog } from "./enrollment-dialogs";

const COLUMNS: GridColumn<EnrollmentListItem>[] = [
  { key: "number", label: "Enrollment", value: (e) => e.number, render: (e) => <Cell title={e.number} sub={SOURCE_LABELS[e.source]} /> },
  {
    key: "client",
    label: "Client and facility",
    value: (e) => `${e.companyName}, ${e.facilityName}`,
    render: (e) => <Cell title={e.companyName} sub={e.facilityName} />,
  },
  { key: "scheme", label: "Scheme", value: (e) => e.schemeName },
  {
    key: "submitted",
    label: "Submitted",
    value: (e) => e.submittedOn ?? "",
    render: (e) => (e.submittedOn ? <span className="num nw">{formatDate(e.submittedOn)}</span> : <Muted>Not yet</Muted>),
  },
  { key: "owner", label: "Owner", value: (e) => e.ownerName ?? "", render: (e) => (e.ownerName ? <Who name={e.ownerName} /> : <Muted>Not assigned</Muted>) },
  { key: "source", label: "Came from", hidden: true, value: (e) => SOURCE_LABELS[e.source] },
  { key: "status", label: "Status", value: (e) => STATUS_LABELS[e.status], render: (e) => <Pill>{STATUS_LABELS[e.status]}</Pill> },
];

const TAB_ORDER: EnrollmentListItem["status"][] = ["Draft", "Submitted", "UnderResearch", "OnHold", "Approved", "Rejected"];

const SEGMENTS = [
  { label: "All" },
  ...TAB_ORDER.map((status) => ({ label: STATUS_LABELS[status], test: (e: EnrollmentListItem) => e.status === status })),
];

/** The enrollments list, used on its own page and on a company's Enrollments tab. */
export function EnrollmentsGrid({
  enrollments,
  rights,
  onDialog,
  withinCompany,
}: {
  enrollments: EnrollmentListItem[];
  rights: ClientRights;
  onDialog: (dialog: EnrollmentDialog) => void;
  /** On a company's page the tabs and filters add nothing. */
  withinCompany?: boolean;
}) {
  const router = useRouter();
  const moves = useEnrollmentMoves();
  return (
    <Grid
      name="Enrollments"
      rows={enrollments}
      rowId={(enrollment) => enrollment.id}
      columns={COLUMNS}
      placeholder="Search number, client or facility"
      sort={["number", -1]}
      segments={withinCompany ? undefined : SEGMENTS}
      filters={
        withinCompany
          ? []
          : [
              { key: "scheme", label: "Scheme" },
              { key: "owner", label: "Owner" },
              { key: "source", label: "Came from" },
            ]
      }
      actions={(enrollment) => [
        { label: "View enrollment", icon: "eye", onSelect: () => router.push(`/enrollments/${enrollment.id}`) },
        rights.update && enrollment.status === "Draft" && { label: "Submit", icon: "send", onSelect: () => void moves.submit(enrollment) },
        rights.update && enrollment.canBePutOnHold && { label: "Put on hold", icon: "pause", onSelect: () => onDialog({ kind: "hold", enrollment }) },
        rights.update && enrollment.status === "OnHold" && { label: "Resume", icon: "play", onSelect: () => void moves.resume(enrollment) },
        rights.update && { label: "Edit enrollment", icon: "pencil", onSelect: () => onDialog({ kind: "edit", enrollment }) },
        rights.remove && { label: "Delete enrollment", icon: "trash-2", danger: true, onSelect: () => onDialog({ kind: "delete", enrollment }) },
      ]}
      onOpen={(enrollment) => router.push(`/enrollments/${enrollment.id}`)}
      empty={
        withinCompany
          ? ["file-pen-line", "No enrollments yet", "An enrollment asks for one audit of one facility."]
          : ["file-pen-line", "No enrollments yet", "Start one yourself, or send the client a link to fill in the form."]
      }
    />
  );
}
