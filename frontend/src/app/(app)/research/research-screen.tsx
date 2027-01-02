"use client";

import { useRouter } from "next/navigation";
import { Cell, Muted } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { PageHead, Pill } from "@/components/ui";
import type { ResearchListItem } from "@/lib/client-types";
import { formatDate } from "@/lib/format";
import { statusLabel } from "./research-model";

const decision = (row: ResearchListItem) => statusLabel(row.status, "Pending");

const CLIENT: GridColumn<ResearchListItem> = {
  key: "client",
  label: "Client",
  value: (row) => `${row.companyName} ${row.enrollmentNumber}`,
  render: (row) => <Cell title={row.companyName} sub={row.enrollmentNumber} />,
};
const SCHEME: GridColumn<ResearchListItem> = { key: "scheme", label: "Scheme", value: (row) => row.schemeName };

/** Shown only to those who may read the findings. Sales sees the result alone. */
const FINDINGS: GridColumn<ResearchListItem>[] = [
  {
    key: "done",
    label: "Checks done",
    value: (row) => row.checksDone ?? 0,
    render: (row) => (
      <div className="row">
        <div className="bar">
          <i style={{ width: `${((row.checksDone ?? 0) / row.checksTotal) * 100}%` }} />
        </div>
        <span className="num nw">
          {row.checksDone ?? 0} of {row.checksTotal}
        </span>
      </div>
    ),
  },
  {
    key: "risk",
    label: "Risk rating",
    value: (row) => row.risk ?? "",
    render: (row) => (row.risk ? <Pill tone={row.risk === "Low" ? "ok" : undefined}>{row.risk}</Pill> : null),
  },
];

const RESULT: GridColumn<ResearchListItem>[] = [
  { key: "decision", label: "Decision", value: decision, render: (row) => <Pill>{decision(row)}</Pill> },
  {
    key: "decided",
    label: "Decided",
    value: (row) => row.decidedOn ?? "",
    render: (row) => (row.decidedOn ? <span className="num nw">{formatDate(row.decidedOn)}</span> : <Muted>Not yet</Muted>),
  },
];

const SEGMENTS = [
  { label: "All" },
  { label: "Open", test: (row: ResearchListItem) => row.status === "Open" },
  { label: "Awaiting approval", test: (row: ResearchListItem) => row.status === "AwaitingApproval" },
  { label: "Older than 12 months", test: (row: ResearchListItem) => row.isOlderThanAllowed },
];

export function ResearchScreen({ research, findings }: { research: ResearchListItem[]; findings: boolean }) {
  const router = useRouter();
  const open = (row: ResearchListItem) => router.push(`/research/${row.id}`);
  return (
    <>
      <PageHead title="Client research" description="Six checks on every client before we quote. Any high finding goes to the Reviewer." />
      <Grid
        name="Client research"
        rows={research}
        rowId={(row) => row.id}
        columns={[CLIENT, SCHEME, ...(findings ? FINDINGS : []), ...RESULT]}
        placeholder="Search client or enrollment"
        segments={SEGMENTS}
        filters={[...(findings ? [{ key: "risk", label: "Risk" }] : []), { key: "decision", label: "Decision" }]}
        actions={findings ? (row) => [{ label: "View research", icon: "eye", onSelect: () => open(row) }] : undefined}
        onOpen={findings ? open : undefined}
        empty={["search-check", "No research yet", "Research starts from a submitted enrollment."]}
      />
    </>
  );
}
