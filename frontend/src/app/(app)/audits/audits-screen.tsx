"use client";

import { useRouter } from "next/navigation";
import { AuditDate } from "@/components/audit-date";
import { Cell } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { LinkButton, PageHead, Pill, Who } from "@/components/ui";
import type { AuditList, AuditListItem } from "@/lib/scheduling-types";
import { COMMUNICATION_LABELS } from "../allocation/allocation-model";
import { AUDIT_STATUS_LABELS } from "../visits/visit-model";
import { useAuditDialogs } from "./audit-dialogs";
import { BEFORE_VISIT, ON_PORTAL, ON_SITE, dateValue } from "./audit-model";

const SEGMENTS = [
  { label: "All" },
  { label: "Before visit", test: (row: AuditListItem) => BEFORE_VISIT.includes(row.status) },
  { label: "On site and review", test: (row: AuditListItem) => ON_SITE.includes(row.status) },
  { label: "On portal", test: (row: AuditListItem) => ON_PORTAL.includes(row.status) },
  { label: "Closed", test: (row: AuditListItem) => row.status === "Closed" },
  { label: "Cancelled", test: (row: AuditListItem) => row.status === "Cancelled" },
];

const COLUMNS: GridColumn<AuditListItem>[] = [
  { key: "audit", label: "Audit", value: (row) => row.number, render: (row) => <div className="nw"><Cell title={row.number} sub={row.schemeName} /></div> },
  { key: "client", label: "Client and facility", value: (row) => `${row.companyName}, ${row.facilityName}`, render: (row) => <Cell title={row.companyName} sub={row.facilityName} /> },
  { key: "scheme", label: "Scheme", value: (row) => row.schemeName, hidden: true },
  {
    key: "type",
    label: "Type",
    value: (row) => (row.communication ? COMMUNICATION_LABELS[row.communication] : "Not set"),
    render: (row) => (row.communication ? <Pill>{COMMUNICATION_LABELS[row.communication]}</Pill> : <span className="muted">Not set</span>),
  },
  { key: "date", label: "Audit date", value: (row) => dateValue(row.date), render: (row) => <AuditDate date={row.date} communication={row.communication} status={row.status} /> },
  {
    key: "auditor",
    label: "Auditor",
    value: (row) => row.auditorName ?? "Not assigned",
    render: (row) => (row.auditorName ? <Who name={row.auditorName} /> : <span className="muted">Not assigned</span>),
  },
  { key: "days", label: "Man-days", right: true, hidden: true, value: (row) => row.manDays },
  { key: "reference", label: "Portal reference", hidden: true, value: (row) => row.portalReference ?? "" },
  { key: "status", label: "Status", value: (row) => AUDIT_STATUS_LABELS[row.status], render: (row) => <Pill>{AUDIT_STATUS_LABELS[row.status]}</Pill> },
];

/** Every audit from payment to closure. */
export function AuditsScreen({ list }: { list: AuditList }) {
  const router = useRouter();
  const dialogs = useAuditDialogs();
  const open = (row: AuditListItem) => router.push(`/audits/${row.auditId}`);

  return (
    <>
      <PageHead
        title="All audits"
        description="Every audit from payment to closure."
        actions={
          list.canUpdate ? (
            <LinkButton kind="p" href="/allocation">
              Allocate auditors
            </LinkButton>
          ) : null
        }
      />
      <Grid
        name="Audits"
        rows={list.items}
        rowId={(row) => row.auditId}
        columns={COLUMNS}
        placeholder="Search audit, client or facility"
        sort={["audit", -1]}
        segments={SEGMENTS}
        filters={[
          { key: "status", label: "Status" },
          { key: "scheme", label: "Scheme" },
          { key: "type", label: "Type" },
          { key: "auditor", label: "Auditor" },
        ]}
        onOpen={open}
        actions={(row) => {
          const booked = list.canUpdate && row.status === "Scheduled";
          return [
            { label: "View audit", icon: "eye", onSelect: () => open(row) },
            list.canUpdate && row.status === "ReadyToSchedule" && { label: "Allocate", icon: "user-search", onSelect: () => router.push(`/allocation/${row.auditId}`) },
            booked && { label: "Reschedule", icon: "calendar-clock", onSelect: () => void dialogs.rescheduleById(row.auditId) },
            booked && { label: "Reassign", icon: "repeat", onSelect: () => dialogs.reassign(row) },
            list.canUpdate && BEFORE_VISIT.includes(row.status) && { label: "Cancel audit", icon: "ban", danger: true, onSelect: () => dialogs.cancel(row) },
          ];
        }}
        empty={["clipboard-list", "No audits yet", "An audit appears here once the advance on its proforma is received."]}
      />
      {dialogs.element}
    </>
  );
}
