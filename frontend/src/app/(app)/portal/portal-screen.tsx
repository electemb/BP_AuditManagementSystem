"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { Cell } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { useToast } from "@/components/overlay";
import { PageHead } from "@/components/ui";
import { formatDate, relativeDay } from "@/lib/format";
import type { PortalLine, PortalList } from "@/lib/scheduling-types";
import { AUDIT_STATUS_LABELS } from "../visits/visit-model";
import { remindAuditor } from "./actions";
import { canMove, subjectOfLine } from "./portal-model";
import { ReferenceForm, StageForm } from "./portal-parts";

const SEGMENTS = [
  { label: "All" },
  { label: "Late", test: (row: PortalLine) => row.late },
  { label: "Not submitted", test: (row: PortalLine) => !row.submittedOn },
  { label: "Published", test: (row: PortalLine) => Boolean(row.publishedOn) },
];

const stageName = (row: PortalLine) => (row.stage === null ? "" : (row.stages[row.stage] ?? ""));
const day = (date: string | null) => (date ? <span className="num nw">{formatDate(date)}</span> : <span className="muted">Not yet</span>);

const COLUMNS: GridColumn<PortalLine>[] = [
  {
    key: "reference",
    label: "Reference",
    value: (row) => `${row.reference ?? "No reference"} ${row.number}`,
    render: (row) => <div className="nw"><Cell title={row.reference ?? "No reference"} sub={row.number} /></div>,
  },
  { key: "client", label: "Client", value: (row) => `${row.companyName}, ${row.facilityName}`, render: (row) => <Cell title={row.companyName} sub={row.facilityName} /> },
  { key: "portal", label: "Portal", value: (row) => row.portalName },
  {
    key: "stage",
    label: "Stage",
    value: stageName,
    render: (row) =>
      row.stage === null ? (
        <span className="muted">Not started</span>
      ) : (
        <div className="cell">
          <span>{stageName(row)}</span>
          <div className="bar" style={{ marginTop: 5 }}>
            <i style={{ width: `${((row.stage + 1) / Math.max(1, row.stages.length)) * 100}%` }} />
          </div>
        </div>
      ),
  },
  {
    key: "updated",
    label: "Last update",
    value: (row) => row.lastUpdateOn ?? "",
    render: (row) =>
      row.lastUpdateOn ? (
        <div className="cell">
          <span className="nw num">{formatDate(row.lastUpdateOn)}</span>
          <small className={row.late ? "bad-t" : ""}>
            {row.late ? "Late, " : ""}
            {row.late ? relativeDay(row.lastUpdateOn).toLowerCase() : relativeDay(row.lastUpdateOn)}
          </small>
        </div>
      ) : (
        <span className="muted">Not yet</span>
      ),
  },
  { key: "submitted", label: "Submitted", value: (row) => row.submittedOn ?? "", render: (row) => day(row.submittedOn) },
  { key: "published", label: "Published", value: (row) => row.publishedOn ?? "", render: (row) => day(row.publishedOn) },
  { key: "auditor", label: "Auditor", hidden: true, value: (row) => row.auditorName },
  { key: "status", label: "Audit status", hidden: true, value: (row) => AUDIT_STATUS_LABELS[row.status] },
];

/** Where each audit stands on the portal of its scheme (SRS FR-PRT-02 and 03). */
export function PortalScreen({ list }: { list: PortalList }) {
  const router = useRouter();
  const toast = useToast();
  const [dialog, setDialog] = useState<{ kind: "reference" | "stage"; row: PortalLine } | null>(null);
  const open = (row: PortalLine) => router.push(`/audits/${row.auditId}?tab=portal`);
  const close = () => setDialog(null);
  const form = dialog && {
    audit: subjectOfLine(dialog.row, list.today),
    onClose: close,
    onSaved: (message: string) => {
      close();
      toast(message);
    },
  };

  async function remind(row: PortalLine) {
    const result = await remindAuditor(row.auditId);
    toast(result.ok ? result.message : result.error, !result.ok);
  }

  return (
    <>
      <PageHead title="Portal tracking" description="Where each audit stands on Sedex and Worldly. Stages are entered by hand." />
      <Grid
        name="Portal tracking"
        rows={list.items}
        rowId={(row) => row.auditId}
        columns={COLUMNS}
        placeholder="Search reference, audit or client"
        sort={["updated", 1]}
        segments={SEGMENTS}
        filters={[
          { key: "portal", label: "Portal" },
          { key: "status", label: "Audit status" },
        ]}
        onOpen={open}
        actions={(row) => [
          { label: "View portal record", icon: "eye", onSelect: () => open(row) },
          list.canUpdate && canMove(row) && { label: "Update stage", icon: "chevrons-right", onSelect: () => setDialog({ kind: "stage", row }) },
          list.canUpdate && { label: row.reference ? "Edit reference" : "Add reference", icon: "pencil", onSelect: () => setDialog({ kind: "reference", row }) },
          list.canUpdate && row.late && { label: "Remind the auditor", icon: "bell", onSelect: () => void remind(row) },
        ]}
        empty={["monitor-check", "Nothing on a portal yet", "An audit appears here after fieldwork. Sales see it once the report is released."]}
      />
      {form ? dialog.kind === "reference" ? <ReferenceForm {...form} /> : <StageForm {...form} /> : null}
    </>
  );
}
