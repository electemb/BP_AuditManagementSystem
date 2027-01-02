"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { Cell, Tabs } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { ConfirmBox, useToast } from "@/components/overlay";
import { PageHead, Pill, Who } from "@/components/ui";
import { formatDate, money, moneyIn, plural } from "@/lib/format";
import type { MarginLine, PayableLine, PayableList } from "@/lib/scheduling-types";
import { approvePayables } from "./actions";
import { STATUS_LABEL, gross } from "./payable-model";
import { usePayableDialogs } from "./payable-parts";

const kind = (row: { external: boolean }) => (row.external ? "External" : "Internal");
const total = <T,>(rows: T[], of: (row: T) => number) => rows.reduce((sum, row) => sum + of(row), 0);
const amount = (value: number) => <span className="num">{money(value)}</span>;

const COLUMNS: GridColumn<PayableLine>[] = [
  { key: "auditor", label: "Auditor", value: (row) => row.auditorName, render: (row) => <Who name={row.auditorName} sub={kind(row)} /> },
  { key: "type", label: "Auditor type", hidden: true, value: kind },
  { key: "audit", label: "Audit", value: (row) => `${row.auditNumber} ${row.companyName}`, render: (row) => <div className="nw"><Cell title={row.auditNumber} sub={row.companyName} /></div> },
  { key: "number", label: "Payable", hidden: true, value: (row) => row.number },
  { key: "raised", label: "Raised", value: (row) => row.raisedOn, render: (row) => <span className="num nw">{formatDate(row.raisedOn)}</span> },
  { key: "fee", label: "Fee", right: true, value: (row) => row.fee, render: (row) => (row.external ? amount(row.fee) : <span className="muted">Employee</span>) },
  {
    key: "expenses",
    label: "Expenses",
    right: true,
    value: (row) => row.expenses,
    render: (row) => (
      <>
        {amount(row.expenses)}
        {row.waitingClaims ? <small className="muted" style={{ display: "block" }}>{row.waitingClaims} not decided</small> : null}
      </>
    ),
  },
  { key: "tax", label: "Tax deducted", right: true, value: (row) => row.taxDeducted, render: (row) => amount(row.taxDeducted) },
  { key: "net", label: "Net", right: true, value: (row) => row.net, render: (row) => <b className="strong num">{money(row.net)}</b> },
  { key: "status", label: "Status", value: (row) => STATUS_LABEL[row.status], render: (row) => <Pill>{STATUS_LABEL[row.status]}</Pill> },
];

const SEGMENTS = [
  { label: "All" },
  { label: "To approve", test: (row: PayableLine) => row.status === "Raised" },
  { label: "Ready to pay", test: (row: PayableLine) => row.status === "Approved" },
  { label: "Paid", test: (row: PayableLine) => row.status === "Paid" },
];

const MARGIN_COLUMNS: GridColumn<MarginLine>[] = [
  { key: "audit", label: "Audit", value: (row) => `${row.auditNumber} ${row.scheme}`, render: (row) => <div className="nw"><Cell title={row.auditNumber} sub={row.scheme} /></div> },
  { key: "scheme", label: "Scheme", hidden: true, value: (row) => row.scheme },
  { key: "client", label: "Client", value: (row) => row.companyName },
  { key: "type", label: "Auditor type", value: kind, render: (row) => <Pill>{kind(row)}</Pill> },
  { key: "revenue", label: "Revenue", right: true, value: (row) => row.revenue, render: (row) => <span className="num">{moneyIn(row.revenue, row.currency)}</span> },
  { key: "fee", label: "Auditor fee", right: true, value: (row) => row.fee, render: (row) => amount(row.fee) },
  { key: "expenses", label: "Expenses", right: true, value: (row) => row.expenses, render: (row) => amount(row.expenses) },
  {
    key: "margin",
    label: "Margin",
    right: true,
    value: (row) => row.margin ?? "",
    render: (row) => (row.margin === null ? <span className="muted">Paid in {row.currency}</span> : <b className="strong num">{money(row.margin)}</b>),
  },
  { key: "percent", label: "Margin %", right: true, value: (row) => (row.marginPercent === null ? "" : Math.round(row.marginPercent)), render: (row) => (row.marginPercent === null ? null : `${Math.round(row.marginPercent)}%`) },
];

function MarginGrid({ items }: { items: MarginLine[] }) {
  const router = useRouter();
  return (
    <Grid
      name="Margin per audit"
      rows={items}
      rowId={(row) => row.auditId}
      columns={MARGIN_COLUMNS}
      placeholder="Search audit or client"
      sort={["percent", 1]}
      filters={[
        { key: "scheme", label: "Scheme" },
        { key: "type", label: "Auditor type" },
      ]}
      onOpen={(row) => router.push(`/audits/${row.auditId}`)}
      totals={(rows) => {
        // Only audits paid in rupees can be added up: no exchange rate is kept.
        const rupees = rows.filter((row) => row.margin !== null);
        const revenue = total(rupees, (row) => row.revenue);
        const margin = total(rupees, (row) => row.margin ?? 0);
        return (
          <span>
            <span className="muted">In rupees: revenue</span> <b className="num">{money(revenue)}</b> <span className="muted">cost</span>{" "}
            <b className="num">{money(revenue - margin)}</b> <span className="muted">margin</span> <b className="num">{money(margin)}</b>
            {revenue ? ` (${Math.round((margin / revenue) * 100)}%)` : ""}
          </span>
        );
      }}
      empty={["chart-column", "No audits yet", "An audit appears here once its fieldwork is done."]}
    />
  );
}

/** What auditors are owed after fieldwork (SRS FR-PAY-01 to 05). */
export function PayablesScreen({ list, margins, canOpenAudits }: { list: PayableList; margins: MarginLine[] | null; canOpenAudits: boolean }) {
  const router = useRouter();
  const toast = useToast();
  const dialogs = usePayableDialogs();
  const [tab, setTab] = useState<"payables" | "margin">("payables");
  const [many, setMany] = useState<{ ids: string[]; sum: number; done: () => void } | null>(null);
  const { items, can } = list;
  const of = (status: PayableLine["status"]) => items.filter((row) => row.status === status);
  const figures: [label: string, value: React.ReactNode, sub: string][] = [
    ["To approve", of("Raised").length, money(total(of("Raised"), gross))],
    ["Ready to pay", of("Approved").length, money(total(of("Approved"), gross))],
    ["Paid", money(total(of("Paid"), gross)), "All records, before tax"],
    ["Tax deducted", money(total(items, (row) => row.taxDeducted)), "Rate to be confirmed by the accountant"],
  ];

  return (
    <>
      <PageHead title="Auditor payables" description="Fees and expenses owed after fieldwork. Operations approves, Finance records the payment." />
      <div className="kpis">
        {figures.map(([label, value, sub]) => (
          <div key={label} className="kpi">
            <span>{label}</span>
            <b className="num">{value}</b>
            <small>{sub}</small>
          </div>
        ))}
      </div>
      {margins ? (
        <Tabs
          value={tab}
          tabs={[
            ["payables", "Payables"],
            ["margin", "Margin per audit"],
          ]}
          onChange={setTab}
        />
      ) : null}
      {tab === "margin" && margins ? (
        <MarginGrid items={margins} />
      ) : (
        <Grid
          name="Auditor payables"
          rows={items}
          rowId={(row) => row.id}
          columns={COLUMNS}
          placeholder="Search auditor or audit"
          sort={["raised", -1]}
          segments={SEGMENTS}
          filters={[{ key: "type", label: "Auditor type" }]}
          onOpen={(row) => void dialogs.view(row.id)}
          bulk={
            can.approve
              ? [
                  {
                    label: "Approve",
                    icon: "check",
                    onRun: (ids, done) => {
                      const chosen = items.filter((row) => ids.includes(row.id) && row.status === "Raised");
                      if (chosen.length) setMany({ ids: chosen.map((row) => row.id), sum: total(chosen, gross), done });
                      else toast("None of these are waiting for approval.", true);
                    },
                  },
                ]
              : undefined
          }
          actions={(row) => [
            { label: "View details", icon: "eye", onSelect: () => void dialogs.view(row.id) },
            canOpenAudits && { label: "Open audit", icon: "clipboard-list", onSelect: () => router.push(`/audits/${row.auditId}`) },
            can.approve && row.status === "Raised" && !row.waitingClaims && { label: "Approve", icon: "check", onSelect: () => void dialogs.approve(row.id) },
            can.pay && row.status === "Approved" && { label: "Record payment", icon: "wallet", onSelect: () => void dialogs.view(row.id, true) },
          ]}
          empty={["wallet", "Nothing owed yet", "A payable appears here when the fieldwork of an audit is done."]}
        />
      )}
      {many ? (
        <ConfirmBox
          title={`Approve ${plural(many.ids.length, "payable")}?`}
          description={`Total ${money(many.sum)}. Finance can then pay them.`}
          confirmLabel="Approve"
          onConfirm={async () => {
            const result = await approvePayables(many.ids);
            toast(result.ok ? result.message : result.error, !result.ok);
            if (result.ok) many.done();
          }}
          onClose={() => setMany(null)}
        />
      ) : (
        dialogs.element
      )}
    </>
  );
}
