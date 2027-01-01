"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { Grid, type GridColumn } from "@/components/grid";
import { useToast } from "@/components/overlay";
import { LinkButton, PageHead, Pill, Who } from "@/components/ui";
import type { AuditorList, AuditorListItem, AuditorOptions } from "@/lib/auditor-types";
import { formatDate } from "@/lib/format";
import { EndEngagement, QualificationForm } from "./auditor-dialogs";
import { QualificationTags } from "./qualification-tags";

const engagement = (row: AuditorListItem) => row.firmName ?? (row.type === "External" ? "Freelance" : "Employee");

const COLUMNS: GridColumn<AuditorListItem>[] = [
  { key: "name", label: "Auditor", value: (row) => `${row.fullName} ${engagement(row)}`, render: (row) => <Who name={row.fullName} sub={engagement(row)} /> },
  { key: "type", label: "Type", value: (row) => row.type, render: (row) => <Pill>{row.type}</Pill> },
  { key: "city", label: "Base city", value: (row) => row.baseCity },
  {
    key: "qualifications",
    label: "Qualifications",
    // The registration numbers are here so the search finds them.
    value: (row) => row.qualifications.map((item) => `${item.schemeName} to ${formatDate(item.validTo)} (${item.registrationNumber})`).join("; "),
    render: (row) => <QualificationTags qualifications={row.qualifications} />,
    noSort: true,
  },
  { key: "languages", label: "Languages", value: (row) => row.languages.join(", "), hidden: true },
  { key: "firm", label: "Audit firm", value: (row) => row.firmName ?? "Independent", hidden: true },
  { key: "status", label: "Status", value: (row) => row.status, render: (row) => <Pill>{row.status}</Pill> },
];

const SEGMENTS = [
  { label: "All" },
  { label: "Internal", test: (row: AuditorListItem) => row.type === "Internal" },
  { label: "External", test: (row: AuditorListItem) => row.type === "External" },
  { label: "Onboarding", test: (row: AuditorListItem) => row.status === "Onboarding" },
  {
    label: "Qualification expiring",
    test: (row: AuditorListItem) => row.status !== "Ended" && row.qualifications.some((item) => item.status !== "Valid"),
  },
];

type Dialog = { kind: "qualification" | "end"; auditor: AuditorListItem };

/** Employees, freelancers and firm auditors in one pool (SRS FR-ADR-01 to 06). */
export function AuditorsScreen({ list, options }: { list: AuditorList; options: AuditorOptions }) {
  const router = useRouter();
  const toast = useToast();
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const open = (row: AuditorListItem) => router.push(`/auditors/${row.id}`);
  const editable = (row: AuditorListItem) => list.canUpdate && row.status !== "Ended";

  return (
    <>
      <PageHead
        title="Auditor pool"
        description="Employees, freelancers and firm auditors in one pool, with qualifications for each scheme."
        actions={
          list.canCreate ? (
            <LinkButton kind="p" icon="plus" href="/auditors/new">
              Add auditor
            </LinkButton>
          ) : null
        }
      />
      <Grid
        name="Auditor pool"
        rows={list.items}
        rowId={(row) => row.id}
        columns={COLUMNS}
        placeholder="Search name, city or registration"
        sort={["name", 1]}
        segments={SEGMENTS}
        filters={[
          { key: "city", label: "Base city" },
          { key: "firm", label: "Audit firm" },
          { key: "status", label: "Status" },
        ]}
        onOpen={open}
        actions={(row) => [
          { label: "View auditor", icon: "eye", onSelect: () => open(row) },
          editable(row) && { label: "Edit", icon: "pencil", onSelect: () => router.push(`/auditors/${row.id}/edit`) },
          editable(row) && { label: "Add qualification", icon: "badge-check", onSelect: () => setDialog({ kind: "qualification", auditor: row }) },
          list.canUpdate && row.status === "Active" && { label: "End engagement", icon: "user-x", danger: true, onSelect: () => setDialog({ kind: "end", auditor: row }) },
        ]}
        empty={["users", "No auditors yet", "Add the employees, freelancers and firm auditors who can be allocated to audits."]}
      />
      {dialog?.kind === "qualification" ? (
        <QualificationForm
          auditor={dialog.auditor}
          options={options}
          onClose={() => setDialog(null)}
          onSaved={(message) => {
            setDialog(null);
            toast(message);
          }}
        />
      ) : null}
      {dialog?.kind === "end" ? <EndEngagement auditor={dialog.auditor} onClose={() => setDialog(null)} /> : null}
    </>
  );
}
