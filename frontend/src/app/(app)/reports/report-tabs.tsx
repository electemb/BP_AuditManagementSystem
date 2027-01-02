"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import type { ReactNode } from "react";
import { AuditDate } from "@/components/audit-date";
import { ColumnPanel, Legend, Ring, RowBars, type Series } from "@/components/charts";
import { Cell, Due } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { DescriptionList, Panel, Pill, Who } from "@/components/ui";
import type { QualificationStatus } from "@/lib/auditor-types";
import type { EnrollmentStatus, ExpiringKyc, InvoiceListItem, LeadStage, QuotationStatus } from "@/lib/client-types";
import { daysUntil, formatDate, lakh, moneyIn, plural } from "@/lib/format";
import type { AuditListItem, AuditStatus, CalendarPeriod, Communication, FindingLine, OfferLine, OfferStatus, ReviewLine } from "@/lib/scheduling-types";
import { COMMUNICATION_LABELS } from "../allocation/allocation-model";
import { dateValue } from "../audits/audit-model";
import { CurrencyTotals } from "../proformas/proformas-screen";
import { AUDIT_STATUS_LABELS } from "../visits/visit-model";
import { bySeverity, daysBetween, daysInside, percent, sixMonths, sum, type ReportFilter } from "./report-model";

type Figure = { label: string; value: ReactNode; sub: string; href?: string };

function Figures({ items }: { items: (Figure | null | false)[] }) {
  return (
    <div className="kpis">
      {items.filter((item) => item !== null && item !== false).map(({ label, value, sub, href }) => {
        const inside = (
          <>
            <span>{label}</span>
            <b className="num">{value}</b>
            <small>{sub}</small>
          </>
        );
        return href ? (
          <Link key={label} className="kpi" href={href}>
            {inside}
          </Link>
        ) : (
          <div key={label} className="kpi">
            {inside}
          </div>
        );
      })}
    </div>
  );
}

const countOf = <T,>(rows: T[], ...wanted: T[]) => rows.filter((row) => wanted.includes(row)).length;
const day = (iso: string) => <span className="num nw">{formatDate(iso)}</span>;

/** A large amount, short. Rupees and dollars are never added up: no exchange rate is kept. */
const inShort = (amount: number, currency: string) => (currency === "INR" ? lakh(amount) : moneyIn(Math.round(amount), currency));

function perCurrency<T extends { currency: string }>(rows: T[], of: (row: T) => number): string {
  const currencies = [...new Set(rows.map((row) => row.currency))].sort();
  return currencies.length ? currencies.map((currency) => inShort(sum(rows.filter((row) => row.currency === currency), of), currency)).join(" + ") : inShort(0, "INR");
}

// ---------- Pipeline ----------

const LEAD_STAGES: LeadStage[] = ["New", "Contacted", "Qualified", "Converted", "Lost"];

export function PipelineReport({
  leads,
  enrollments,
  quotations,
  awaitingPayment,
  audits,
}: {
  leads: { stage: LeadStage; value: number }[] | null;
  enrollments: EnrollmentStatus[] | null;
  quotations: { status: QuotationStatus; currency: string; total: number }[] | null;
  awaitingPayment: number | null;
  audits: AuditStatus[] | null;
}) {
  const open = leads?.filter((lead) => lead.stage !== "Lost" && lead.stage !== "Converted") ?? [];
  const accepted = quotations?.filter((quotation) => quotation.status === "Accepted") ?? [];
  const decided = quotations?.filter((quotation) => ["Accepted", "Rejected", "Expired"].includes(quotation.status)).length ?? 0;
  const stages: [label: string, value: number | null][] = [
    ["Open leads", leads && open.length],
    ["Enrollments", enrollments && countOf(enrollments, "Draft", "Submitted")],
    ["Under research", enrollments && countOf(enrollments, "UnderResearch")],
    ["Quotations open", quotations && quotations.filter((quotation) => ["Draft", "Sent", "Negotiation"].includes(quotation.status)).length],
    ["Awaiting payment", awaitingPayment],
    ["Ready to schedule", audits && countOf(audits, "ReadyToSchedule")],
    ["Scheduled", audits && countOf(audits, "Scheduled")],
    ["In progress", audits && countOf(audits, "InProgress", "FieldworkDone")],
    ["Under review", audits && countOf(audits, "UnderReview", "Returned")],
    ["Submitted on portal", audits && countOf(audits, "SubmittedOnPortal")],
    ["Report released", audits && countOf(audits, "ReportReleased", "FindingsOpen")],
  ];
  return (
    <>
      {quotations || leads ? (
        <Figures
          items={[
            quotations && { label: "Quotations accepted", value: accepted.length, sub: `${perCurrency(accepted, (row) => row.total)} with tax` },
            quotations && { label: "Win rate", value: percent(accepted.length, decided), sub: "Accepted of decided quotations" },
            leads && { label: "Lead value open", value: lakh(sum(open, (lead) => lead.value)), sub: "Sales estimate" },
          ]}
        />
      ) : null}
      <div className="cols">
        <div className={leads ? "c7" : "c12"}>
          <Panel title="Records at each stage">
            <RowBars bars={stages.flatMap(([label, value]) => (value === null ? [] : [{ label, value }]))} />
          </Panel>
        </div>
        {leads ? (
          <div className="c5">
            <Panel title="Lead stages">
              <Ring parts={LEAD_STAGES.map((stage) => ({ label: stage, value: leads.filter((lead) => lead.stage === stage).length }))} unit="leads" />
            </Panel>
          </div>
        ) : null}
      </div>
    </>
  );
}

// ---------- Allocation ----------

const OFFER_RESULTS: [OfferStatus, string][] = [
  ["Accepted", "Accepted"],
  ["Offered", "Waiting for a reply"],
  ["Declined", "Declined"],
  ["Expired", "Expired"],
  ["Withdrawn", "Withdrawn"],
];

const DECLINED_COLUMNS: GridColumn<OfferLine>[] = [
  { key: "auditor", label: "Auditor", value: (row) => row.auditorName, render: (row) => <Who name={row.auditorName} /> },
  { key: "audit", label: "Audit", value: (row) => row.auditNumber, render: (row) => <span className="num nw">{row.auditNumber}</span> },
  { key: "reason", label: "Reason", value: (row) => row.reason ?? "Not given" },
  { key: "sent", label: "Offered", value: (row) => row.sentOn, render: (row) => day(row.sentOn) },
];

export function AllocationReport({ offers, unassigned }: { offers: OfferLine[]; unassigned: number | null }) {
  const of = (status: OfferStatus) => offers.filter((offer) => offer.status === status);
  const answered = of("Accepted").length + of("Declined").length;
  return (
    <>
      <Figures
        items={[
          unassigned !== null && { label: "Unassigned audits", value: unassigned, sub: "Ready to schedule", href: "/allocation" },
          { label: "Awaiting reply", value: of("Offered").length, sub: "Open offers" },
          { label: "Acceptance rate", value: percent(of("Accepted").length, answered), sub: "Of offers answered" },
        ]}
      />
      <div className="stack">
        <Panel title="Offers by result">
          <Ring parts={OFFER_RESULTS.map(([status, label]) => ({ label, value: of(status).length }))} unit="offers" />
        </Panel>
        <h2>Why offers were declined</h2>
        <Grid
          name="Declined offers"
          rows={of("Declined")}
          rowId={(row) => row.id}
          columns={DECLINED_COLUMNS}
          placeholder="Search auditor or audit"
          sort={["sent", -1]}
          filters={[{ key: "reason", label: "Reason" }]}
          empty={["circle-check", "No declined offers", "Reasons appear here when an auditor declines."]}
        />
      </div>
    </>
  );
}

// ---------- Auditor utilisation ----------

type Utilisation = { id: string; name: string; type: "Internal" | "External"; audits: number; manDays: number; leave: number };

const KIND_COLOUR = { Internal: 2, External: 4 } as const;

const UTILISATION_COLUMNS: GridColumn<Utilisation>[] = [
  { key: "name", label: "Auditor", value: (row) => row.name, render: (row) => <Who name={row.name} /> },
  { key: "type", label: "Type", value: (row) => row.type, render: (row) => <Pill>{row.type}</Pill> },
  { key: "audits", label: "Audits", right: true, value: (row) => row.audits },
  { key: "days", label: "Man-days", right: true, value: (row) => row.manDays },
  { key: "leave", label: "Leave days", right: true, value: (row) => row.leave },
];

export function UtilisationReport({
  filter,
  auditors,
  visits,
  leave,
}: {
  filter: ReportFilter;
  auditors: { id: string; name: string; type: "Internal" | "External" }[];
  visits: { auditorId: string | null; manDays: number }[];
  leave: { auditorId: string; leave: CalendarPeriod[] }[];
}) {
  const router = useRouter();
  const rows: Utilisation[] = auditors.map((auditor) => {
    const mine = visits.filter((visit) => visit.auditorId === auditor.id);
    const away = leave.find((entry) => entry.auditorId === auditor.id)?.leave ?? [];
    return { ...auditor, audits: mine.length, manDays: sum(mine, (visit) => visit.manDays), leave: sum(away, (period) => daysInside(filter, period.from, period.to)) };
  });
  const busy = rows.filter((row) => row.manDays).sort((a, b) => b.manDays - a.manDays);
  const daysOf = (type: Utilisation["type"]) => sum(rows.filter((row) => row.type === type), (row) => row.manDays);
  return (
    <div className="cols">
      <div className="c7">
        <Panel title="Man-days by auditor" description={`Audits with a check-in, by the day of the visit.${busy.length > 15 ? " The 15 busiest." : ""}`}>
          <RowBars
            bars={busy.slice(0, 15).map((row) => ({ id: row.id, label: row.name, value: row.manDays, colour: KIND_COLOUR[row.type], note: `${row.type}, ${plural(row.audits, "audit")}` }))}
            empty="No visits in this period."
          />
          {busy.length ? (
            <div style={{ marginTop: 16 }}>
              <Legend items={[["Internal", KIND_COLOUR.Internal], ["External", KIND_COLOUR.External]]} />
            </div>
          ) : null}
        </Panel>
      </div>
      <div className="c5">
        <Panel title="Internal and external">
          <Ring
            parts={[
              { label: "Internal", value: daysOf("Internal"), colour: KIND_COLOUR.Internal },
              { label: "External", value: daysOf("External"), colour: KIND_COLOUR.External },
            ]}
            unit="man-days"
          />
        </Panel>
      </div>
      <div className="c12">
        <Grid
          name="Auditor utilisation"
          rows={rows}
          rowId={(row) => row.id}
          columns={UTILISATION_COLUMNS}
          placeholder="Search auditor"
          sort={["days", -1]}
          filters={[{ key: "type", label: "Type" }]}
          onOpen={(row) => router.push(`/auditors/${row.id}`)}
          empty={["users", "No active auditors", "Auditors appear here once their onboarding is done."]}
        />
      </div>
    </div>
  );
}

// ---------- Scheduling ----------

const TYPES: Communication[] = ["Announced", "SemiAnnounced", "Unannounced"];

const AUDIT_COLUMNS: GridColumn<AuditListItem>[] = [
  { key: "audit", label: "Audit", value: (row) => `${row.number} ${row.schemeName}`, render: (row) => <div className="nw"><Cell title={row.number} sub={row.schemeName} /></div> },
  { key: "client", label: "Client", value: (row) => `${row.companyName} ${row.facilityName}`, render: (row) => <Cell title={row.companyName} sub={row.facilityName} /> },
  { key: "type", label: "Type", value: (row) => (row.communication ? COMMUNICATION_LABELS[row.communication] : "Not set") },
  { key: "date", label: "Audit date", value: (row) => dateValue(row.date), render: (row) => <AuditDate date={row.date} communication={row.communication} status={row.status} /> },
  { key: "auditor", label: "Auditor", value: (row) => row.auditorName ?? "", render: (row) => row.auditorName ?? <span className="muted">Not assigned</span> },
  { key: "moved", label: "Times moved", right: true, value: (row) => row.timesRescheduled },
  { key: "status", label: "Status", value: (row) => AUDIT_STATUS_LABELS[row.status], render: (row) => <Pill>{AUDIT_STATUS_LABELS[row.status]}</Pill> },
];

export function SchedulingReport({ audits }: { audits: AuditListItem[] }) {
  const router = useRouter();
  const schemes = [...new Set(audits.map((audit) => audit.schemeName))].sort();
  const live = audits.filter((audit) => audit.status !== "Cancelled");
  return (
    <div className="cols">
      <div className="c7">
        <ColumnPanel
          title="Audits by scheme and type"
          description="Audits whose type is set"
          columns={schemes}
          series={TYPES.map((type, index): Series => ({
            name: COMMUNICATION_LABELS[type],
            colour: index + 1,
            values: schemes.map((scheme) => audits.filter((audit) => audit.schemeName === scheme && audit.communication === type).length),
          }))}
        />
      </div>
      <div className="c5">
        <Panel title="Dates set">
          <DescriptionList
            one
            items={[
              ["With a date", live.filter((audit) => audit.date.set).length],
              ["Still to be dated", live.filter((audit) => !audit.date.set).length],
              ["Rescheduled", audits.filter((audit) => audit.timesRescheduled > 0).length],
              ["Cancelled", audits.length - live.length],
            ]}
          />
        </Panel>
      </div>
      <div className="c12">
        <Grid
          name="Scheduling report"
          rows={audits.filter((audit) => audit.date.set)}
          rowId={(row) => row.auditId}
          columns={AUDIT_COLUMNS}
          placeholder="Search audit, client or auditor"
          sort={["date", -1]}
          segments={[
            { label: "With a date" },
            { label: "Rescheduled", test: (row) => row.timesRescheduled > 0 },
            { label: "Cancelled", test: (row) => row.status === "Cancelled" },
          ]}
          filters={[
            { key: "type", label: "Type" },
            { key: "status", label: "Status" },
          ]}
          onOpen={(row) => router.push(`/audits/${row.auditId}`)}
          empty={["calendar-days", "No dated audits", "Change the scheme or the dates above."]}
        />
      </div>
    </div>
  );
}

// ---------- Quality ----------

type Quality = { name: string; reviewed: number; returned: number };

const QUALITY_COLUMNS: GridColumn<Quality>[] = [
  { key: "name", label: "Auditor", value: (row) => row.name, render: (row) => <Who name={row.name} /> },
  { key: "reviewed", label: "Reviewed", right: true, value: (row) => row.reviewed },
  { key: "returned", label: "Returned", right: true, value: (row) => row.returned },
  { key: "rate", label: "Return rate", right: true, value: (row) => Math.round((row.returned / row.reviewed) * 100), render: (row) => percent(row.returned, row.reviewed) },
];

export function QualityReport({ reviews, released }: { reviews: ReviewLine[]; released: { lastDay: string; publishedOn: string }[] }) {
  const returned = (rows: ReviewLine[]) => rows.filter((review) => review.timesReturned > 0).length;
  const rows = [...new Set(reviews.map((review) => review.auditorName))].map((name): Quality => {
    const mine = reviews.filter((review) => review.auditorName === name);
    return { name, reviewed: mine.length, returned: returned(mine) };
  });
  const average = released.length ? plural(Math.round(sum(released, (row) => daysBetween(row.lastDay, row.publishedOn)) / released.length), "day") : "None yet";
  return (
    <>
      <Figures
        items={[
          { label: "Sent for review", value: reviews.length, sub: "Audits" },
          { label: "Returned at least once", value: percent(returned(reviews), reviews.length), sub: "Of audits sent for review" },
          { label: "Audit to release", value: average, sub: `Average of ${plural(released.length, "released report")}` },
        ]}
      />
      <Grid
        name="Return rate by auditor"
        rows={rows}
        rowId={(row) => row.name}
        columns={QUALITY_COLUMNS}
        placeholder="Search auditor"
        sort={["rate", -1]}
        empty={["clipboard-check", "No reviews yet", "Figures appear once audits are sent for internal review."]}
      />
    </>
  );
}

// ---------- Findings ----------

const findingStatus = (row: FindingLine) => (row.overdue ? "Overdue" : row.status);

const FINDING_COLUMNS: GridColumn<FindingLine>[] = [
  { key: "title", label: "Finding", value: (row) => `${row.title} ${row.reference}`, render: (row) => <Cell title={row.title} sub={row.reference} /> },
  { key: "client", label: "Client", value: (row) => `${row.companyName} ${row.auditNumber}`, render: (row) => <Cell title={row.companyName} sub={row.auditNumber} /> },
  { key: "scheme", label: "Scheme", value: (row) => row.schemeName },
  { key: "severity", label: "Severity", value: (row) => row.severity, render: (row) => <Pill>{row.severity}</Pill> },
  { key: "raised", label: "Raised", value: (row) => row.raisedOn, render: (row) => day(row.raisedOn) },
  { key: "due", label: "Due", value: (row) => row.dueOn, render: (row) => <Due date={row.dueOn} done={row.status === "Closed"} /> },
  { key: "status", label: "Status", value: findingStatus, render: (row) => <Pill>{findingStatus(row)}</Pill> },
];

export function FindingsReport({ items }: { items: FindingLine[] }) {
  const router = useRouter();
  const open = items.filter((item) => item.status !== "Closed");
  const closed = items.filter((item) => item.status === "Closed");
  const onTime = closed.filter((item) => item.closedOn && item.closedOn <= item.dueOn).length;
  const groups = (key: (row: FindingLine) => string, compare?: (a: string, b: string) => number): { columns: string[]; series: Series[] } => {
    const columns = [...new Set(items.map(key))].sort(compare);
    const values = (test: (row: FindingLine) => boolean) => columns.map((column) => items.filter((item) => key(item) === column && test(item)).length);
    return {
      columns,
      series: [
        { name: "Closed", colour: 1, values: values((item) => item.status === "Closed") },
        { name: "Open", colour: 2, values: values((item) => item.status !== "Closed" && !item.overdue) },
        { name: "Overdue", colour: 3, values: values((item) => item.overdue) },
      ],
    };
  };
  return (
    <>
      <Figures
        items={[
          { label: "Open", value: open.length, sub: "Not closed on the portal" },
          { label: "Overdue", value: items.filter((item) => item.overdue).length, sub: "Past the due date" },
          { label: "Closed on time", value: percent(onTime, closed.length), sub: `Of ${plural(closed.length, "closed finding")}` },
        ]}
      />
      <div className="cols">
        <div className="c6">
          <ColumnPanel title="Findings by severity" stacked {...groups((row) => row.severity, bySeverity)} />
        </div>
        <div className="c6">
          <ColumnPanel title="Findings by scheme" stacked {...groups((row) => row.schemeName)} />
        </div>
        <div className="c12">
          <Grid
            name="Findings in this report"
            rows={items}
            rowId={(row) => row.id}
            columns={FINDING_COLUMNS}
            placeholder="Search title, reference or client"
            sort={["due", 1]}
            segments={[
              { label: "All" },
              { label: "Open", test: (row) => row.status !== "Closed" },
              { label: "Overdue", test: (row) => row.overdue },
              { label: "Closed", test: (row) => row.status === "Closed" },
            ]}
            filters={[{ key: "severity", label: "Severity" }]}
            onOpen={(row) => router.push(`/audits/${row.auditId}?tab=findings`)}
            empty={["flag", "No findings", "Change the scheme or the dates above."]}
          />
        </div>
      </div>
    </>
  );
}

// ---------- Finance ----------

const INVOICE_COLUMNS: GridColumn<InvoiceListItem>[] = [
  { key: "invoice", label: "Invoice", value: (row) => row.number, render: (row) => <span className="num nw strong">{row.number}</span> },
  { key: "client", label: "Client", value: (row) => row.companyName },
  { key: "scheme", label: "Scheme", value: (row) => row.schemeName },
  { key: "issued", label: "Issued", value: (row) => row.issuedOn, render: (row) => day(row.issuedOn) },
  { key: "currency", label: "Currency", hidden: true, value: (row) => row.currency },
  { key: "total", label: "Total", right: true, value: (row) => row.total, render: (row) => <span className="num">{moneyIn(row.total, row.currency)}</span> },
  { key: "balance", label: "Balance", right: true, value: (row) => row.balance, render: (row) => <span className="num">{moneyIn(row.balance, row.currency)}</span> },
];

/** An amount for the side of a chart: 15L, 1.2Cr or $20k. */
function onAxis(amount: number, currency: string): string {
  const cut = (size: number, unit: string) => `${Math.round((amount / size) * 10) / 10}${unit}`;
  const sign = currency === "INR" ? "\u20B9" : "$";
  if (currency === "INR" && amount >= 1e7) return sign + cut(1e7, "Cr");
  if (currency === "INR" && amount >= 1e5) return sign + cut(1e5, "L");
  if (currency !== "INR" && amount >= 1e6) return sign + cut(1e6, "M");
  return sign + (amount >= 1e3 ? cut(1e3, "k") : amount);
}

const COLOURS = 5;

function Billing({ currency, invoices, schemes, lastDay }: { currency: string; invoices: InvoiceListItem[]; schemes: string[]; lastDay: string }) {
  const months = sixMonths(lastDay);
  // A scheme keeps its colour whatever is filtered. When there are more schemes than colours, the last colour is for all the others.
  const colourOf = (scheme: string) => {
    const index = schemes.indexOf(scheme);
    return schemes.length <= COLOURS || index < COLOURS - 1 ? index + 1 : COLOURS;
  };
  const present = [...new Set(invoices.map((invoice) => colourOf(invoice.schemeName)))].sort();
  const series = present.map((colour): Series => {
    const mine = invoices.filter((invoice) => colourOf(invoice.schemeName) === colour);
    return {
      name: schemes.length > COLOURS && colour === COLOURS ? "Other schemes" : schemes[colour - 1],
      colour,
      values: months.map((month) => sum(mine.filter((invoice) => invoice.issuedOn.startsWith(month.key)), (invoice) => invoice.total)),
    };
  });
  const clients = [...new Set(invoices.map((invoice) => invoice.companyId))]
    .map((id) => {
      const mine = invoices.filter((invoice) => invoice.companyId === id);
      return { id, label: mine[0].companyName, value: sum(mine, (invoice) => invoice.total), colour: 2 };
    })
    .sort((a, b) => b.value - a.value)
    .slice(0, 7);
  const format = (value: number) => inShort(value, currency);
  return (
    <>
      <div className="c8">
        <ColumnPanel title={`Billed by scheme, in ${currency === "INR" ? "rupees" : "dollars"}`} description={`The six months to ${months[5].label} ${lastDay.slice(0, 4)}, with tax`} stacked columns={months.map((month) => month.label)} series={series} format={format} short={(value) => onAxis(value, currency)} />
      </div>
      <div className="c4">
        <Panel title="Largest clients" description="By amount billed">
          <RowBars bars={clients} format={format} />
        </Panel>
      </div>
    </>
  );
}

export function FinanceReport({ schemes, lastDay, invoices, auditorCost }: { schemes: string[]; lastDay: string; invoices: InvoiceListItem[]; auditorCost: number | null }) {
  const router = useRouter();
  const currencies = [...new Set(invoices.map((invoice) => invoice.currency))].sort();
  return (
    <>
      <Figures
        items={[
          { label: "Billed", value: perCurrency(invoices, (row) => row.total), sub: `${plural(invoices.length, "invoice")}, with tax` },
          { label: "Collected or credited", value: perCurrency(invoices, (row) => row.total - row.balance), sub: "Receipts and credit notes" },
          { label: "Outstanding", value: perCurrency(invoices, (row) => row.balance), sub: "See Outstanding for ageing", href: "/ageing" },
          auditorCost !== null && { label: "Auditor cost", value: lakh(auditorCost), sub: "See margin per audit", href: "/payables" },
        ]}
      />
      <div className="cols">
        {currencies.map((currency) => (
          <Billing key={currency} currency={currency} invoices={invoices.filter((invoice) => invoice.currency === currency)} schemes={schemes} lastDay={lastDay} />
        ))}
        <div className="c12">
          <Grid
            name="Invoices in this report"
            rows={invoices}
            rowId={(row) => row.id}
            columns={INVOICE_COLUMNS}
            placeholder="Search invoice or client"
            sort={["issued", -1]}
            onOpen={(row) => router.push(`/invoices/${row.id}`)}
            totals={(rows) => (
              <CurrencyTotals
                rows={rows}
                columns={[
                  ["Total", (row) => row.total],
                  ["Balance", (row) => row.balance],
                ]}
              />
            )}
            empty={["receipt-indian-rupee", "No invoices", "Change the scheme or the dates above."]}
          />
        </div>
      </div>
    </>
  );
}

// ---------- Compliance ----------

type QualificationLine = { id: string; auditorId: string; name: string; scheme: string; validTo: string; status: QualificationStatus };

const QUALIFICATION_DAYS = 120;

const KYC_COLUMNS: GridColumn<ExpiringKyc>[] = [
  { key: "client", label: "Client", value: (row) => `${row.companyName} ${row.type}`, render: (row) => <Cell title={row.companyName} sub={row.type} /> },
  { key: "expires", label: "Expires", value: (row) => row.expiresOn, render: (row) => <Due date={row.expiresOn} /> },
];

const QUALIFICATION_COLUMNS: GridColumn<QualificationLine>[] = [
  { key: "auditor", label: "Auditor", value: (row) => `${row.name} ${row.scheme}`, render: (row) => <Cell title={row.name} sub={row.scheme} /> },
  { key: "to", label: "Valid to", value: (row) => row.validTo, render: (row) => <Due date={row.validTo} /> },
];

/** How things stand today, so the scheme and the dates do not apply. */
export function ComplianceReport({
  consents,
  openRequests,
  kyc,
  qualifications,
}: {
  consents: { active: number; withdrawn: number } | null;
  openRequests: number | null;
  kyc: ExpiringKyc[] | null;
  qualifications: QualificationLine[] | null;
}) {
  const router = useRouter();
  return (
    <>
      <Figures
        items={[
          consents && { label: "Consents active", value: consents.active, sub: `${consents.withdrawn} withdrawn`, href: "/consent" },
          openRequests !== null && { label: "Data requests open", value: openRequests, sub: "30-day limit", href: "/data-requests" },
          kyc && { label: "KYC expiring", value: kyc.filter((row) => daysUntil(row.expiresOn) <= 30).length, sub: "In 30 days or expired" },
          qualifications && { label: "Qualifications expiring", value: qualifications.filter((row) => row.status !== "Valid").length, sub: "Soon or expired" },
        ]}
      />
      <div className="cols">
        {kyc ? (
          <div className="c6 stack">
            <h2>KYC documents expiring</h2>
            <Grid
              name="KYC expiring"
              rows={kyc}
              rowId={(row) => row.id}
              columns={KYC_COLUMNS}
              placeholder="Search client"
              sort={["expires", 1]}
              onOpen={(row) => router.push(`/companies/${row.companyId}`)}
              empty={["circle-check", "Nothing expires", "No KYC document expires in the next 90 days."]}
            />
          </div>
        ) : null}
        {qualifications ? (
          <div className="c6 stack">
            <h2>Auditor qualifications expiring</h2>
            <Grid
              name="Qualifications expiring"
              rows={qualifications.filter((row) => daysUntil(row.validTo) <= QUALIFICATION_DAYS)}
              rowId={(row) => row.id}
              columns={QUALIFICATION_COLUMNS}
              placeholder="Search auditor"
              sort={["to", 1]}
              onOpen={(row) => router.push(`/auditors/${row.auditorId}`)}
              empty={["circle-check", "Nothing expires", `No qualification expires in the next ${QUALIFICATION_DAYS} days.`]}
            />
          </div>
        ) : null}
      </div>
    </>
  );
}
