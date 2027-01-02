"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { Cell, Tabs } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { useToast } from "@/components/overlay";
import { PageHead, Pill, Who } from "@/components/ui";
import { formatDate, formatDateTime, money, todayIso } from "@/lib/format";
import type { ExpenseLine, ExpenseList, VisitLine, VisitList } from "@/lib/scheduling-types";
import { approveExpenses } from "./actions";
import { expenseText, metres, visitPill } from "./visit-model";
import { VisitPill, useOfficeDialogs, useReceipt } from "./visit-parts";

type Tab = "visits" | "expenses";

const VISIT_SEGMENTS = (radius: number) => [
  { label: "All" },
  { label: `Outside ${metres(radius)}`, test: (row: VisitLine) => row.state === "Outside" },
  { label: "Confirmed manually", test: (row: VisitLine) => row.state === "Manual" },
  { label: "On site now", test: (row: VisitLine) => row.checkInAt !== null && row.checkOutAt === null },
  { label: "Not arrived", test: (row: VisitLine) => row.checkInAt === null },
];

const EXPENSE_SEGMENTS = [
  { label: "All" },
  { label: "To approve", test: (row: ExpenseLine) => row.status === "Submitted" },
  { label: "Approved", test: (row: ExpenseLine) => row.status === "Approved" },
  { label: "Rejected", test: (row: ExpenseLine) => row.status === "Rejected" },
];

/** What the list shows before the auditor arrives: the planned day, or that it is kept from this reader. */
function planned(row: VisitLine) {
  if (row.date.sealed) return <span className="muted">Date sealed</span>;
  return <span className="muted nw">Due {formatDate(row.date.firstDay)}</span>;
}

function visitColumns(radius: number): GridColumn<VisitLine>[] {
  return [
    { key: "audit", label: "Audit", value: (row) => `${row.number} ${row.companyName} ${row.facilityName}`, render: (row) => <div className="nw"><Cell title={row.number} sub={row.companyName} /></div> },
    { key: "facility", label: "Facility", value: (row) => row.facilityName, hidden: true },
    { key: "auditor", label: "Auditor", value: (row) => row.auditorName, render: (row) => <Who name={row.auditorName} /> },
    {
      key: "in",
      label: "Check-in",
      value: (row) => row.checkInAt ?? "",
      render: (row) => (row.checkInAt ? <span className="num nw">{formatDateTime(row.checkInAt)}</span> : planned(row)),
    },
    {
      key: "out",
      label: "Check-out",
      value: (row) => row.checkOutAt ?? "",
      render: (row) => (row.checkOutAt ? <span className="num nw">{formatDateTime(row.checkOutAt)}</span> : row.checkInAt ? <span className="muted">Not yet</span> : null),
    },
    { key: "days", label: "Days on site", right: true, value: (row) => row.daysOnSite ?? "" },
    {
      key: "distance",
      label: "Distance from pin",
      right: true,
      value: (row) => row.distanceMetres ?? "",
      render: (row) =>
        row.distanceMetres === null ? null : (
          <span className="num" style={row.state === "Outside" ? { color: "var(--bad)", fontWeight: 600 } : undefined}>
            {metres(row.distanceMetres)}
          </span>
        ),
    },
    { key: "status", label: "Status", value: (row) => visitPill(row.state, radius)[0], render: (row) => <VisitPill state={row.state} radius={radius} /> },
  ];
}

/** Check-ins from auditors' phones, and what they claim afterwards (SRS FR-VIS-01 to 06). */
export function VisitsScreen({ visits, expenses }: { visits: VisitList | null; expenses: ExpenseList | null }) {
  const router = useRouter();
  const toast = useToast();
  const dialogs = useOfficeDialogs();
  const openReceipt = useReceipt();
  const [tab, setTab] = useState<Tab>(visits ? "visits" : "expenses");
  const open = (auditId: string) => router.push(`/visits/${auditId}`);
  const waiting = expenses?.items.filter((expense) => expense.status === "Submitted").length ?? 0;

  const expenseColumns: GridColumn<ExpenseLine>[] = [
    { key: "auditor", label: "Auditor", value: (row) => row.auditorName, render: (row) => <Who name={row.auditorName} /> },
    { key: "audit", label: "Audit", value: (row) => `${row.auditNumber} ${row.companyName}`, render: (row) => <div className="nw"><Cell title={row.auditNumber} sub={row.companyName} /></div> },
    { key: "number", label: "Claim", value: (row) => row.number, hidden: true },
    { key: "date", label: "Date", value: (row) => row.spentOn, render: (row) => <span className="num nw">{formatDate(row.spentOn)}</span> },
    { key: "type", label: "Type", value: (row) => row.type, render: (row) => <Cell title={row.type} sub={expenseText({ ...row, kilometres: null })} /> },
    { key: "km", label: "Km", right: true, value: (row) => row.kilometres ?? "" },
    { key: "amount", label: "Amount", right: true, value: (row) => row.amount, render: (row) => <span className="num">{money(row.amount)}</span> },
    {
      key: "receipt",
      label: "Receipt",
      noSort: true,
      value: (row) => row.receiptFileName,
      render: (row) => (
        <button
          type="button"
          className="lk"
          onClick={(event) => {
            event.stopPropagation();
            void openReceipt(row);
          }}
        >
          View
        </button>
      ),
    },
    { key: "reason", label: "Reason", value: (row) => row.reason ?? "", hidden: true },
    { key: "status", label: "Status", value: (row) => row.status, render: (row) => <Pill>{row.status}</Pill> },
  ];

  return (
    <>
      <PageHead title="Visits and expenses" description="Check-ins from auditors' phones, and what they claim afterwards." />
      {visits && expenses ? (
        <Tabs
          value={tab}
          tabs={[
            ["visits", "Visits"],
            ["expenses", "Expenses", waiting],
          ]}
          onChange={setTab}
        />
      ) : null}
      {tab === "visits" && visits ? (
        <Grid
          name="Visits"
          rows={visits.items}
          rowId={(row) => row.auditId}
          columns={visitColumns(visits.radiusMetres)}
          placeholder="Search audit, client or auditor"
          sort={["in", -1]}
          segments={VISIT_SEGMENTS(visits.radiusMetres)}
          filters={[{ key: "auditor", label: "Auditor" }]}
          onOpen={(row) => open(row.auditId)}
          actions={(row) => [
            { label: "View visit", icon: "eye", onSelect: () => open(row.auditId) },
            visits.canConfirm && row.checkInAt === null && { label: "Confirm manually", icon: "check", onSelect: () => dialogs.manual(row.auditId, row.facilityName, todayIso()) },
          ]}
          empty={["map-pin", "No visits yet", "An audit appears here once an auditor has accepted it."]}
        />
      ) : null}
      {tab === "expenses" && expenses ? (
        <Grid
          name="Expenses"
          rows={expenses.items}
          rowId={(row) => row.id}
          columns={expenseColumns}
          placeholder="Search auditor or audit"
          sort={["date", -1]}
          segments={EXPENSE_SEGMENTS}
          filters={[
            { key: "type", label: "Type" },
            { key: "auditor", label: "Auditor" },
          ]}
          onOpen={(row) => open(row.auditId)}
          totals={(rows) => (
            <span>
              <span className="muted">Total</span> <b className="num">{money(rows.reduce((sum, row) => sum + row.amount, 0))}</b>
            </span>
          )}
          bulk={
            expenses.canApprove
              ? [
                  {
                    label: "Approve",
                    icon: "check",
                    onRun: async (ids, done) => {
                      const result = await approveExpenses(ids);
                      toast(result.ok ? result.message : result.error, !result.ok);
                      done();
                    },
                  },
                ]
              : undefined
          }
          actions={(row) => [
            { label: "View receipt", icon: "receipt", onSelect: () => void openReceipt(row) },
            { label: "View audit", icon: "eye", onSelect: () => open(row.auditId) },
            expenses.canApprove && row.status === "Submitted" && { label: "Approve", icon: "check", onSelect: () => void dialogs.approve(row) },
            expenses.canApprove && row.status === "Submitted" && { label: "Reject", icon: "x", danger: true, onSelect: () => dialogs.reject(row) },
          ]}
          empty={["receipt", "No expenses yet", "Auditors claim travel, food and lodging after a visit."]}
        />
      ) : null}
      {dialogs.element}
    </>
  );
}
