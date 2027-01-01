"use client";

import { useRouter } from "next/navigation";
import { Grid, type GridColumn } from "@/components/grid";
import { PageHead, Panel } from "@/components/ui";
import type { OutstandingRow } from "@/lib/client-types";
import { moneyIn } from "@/lib/format";
import { CurrencyTotals } from "../proformas/proformas-screen";

const BUCKETS = ["Not yet due", "1 to 30 days", "31 to 60 days", "61 to 90 days", "Over 90 days"];

const COLUMNS: GridColumn<OutstandingRow>[] = [
  { key: "client", label: "Client", value: (row) => row.companyName, render: (row) => <b>{row.companyName}</b> },
  { key: "currency", label: "Currency", value: (row) => row.currency },
  ...BUCKETS.map(
    (label, index): GridColumn<OutstandingRow> => ({
      key: `bucket${index}`,
      label,
      right: true,
      value: (row) => row.buckets[index],
      render: (row) => (row.buckets[index] ? moneyIn(row.buckets[index], row.currency) : <span className="muted">0</span>),
    }),
  ),
  { key: "total", label: "Total", right: true, value: (row) => row.total, render: (row) => <b>{moneyIn(row.total, row.currency)}</b> },
];

/** What clients still owe on tax invoices, by how late it is (SRS FR-FIN-06). */
export function OutstandingScreen({ rows }: { rows: OutstandingRow[] }) {
  const router = useRouter();
  const currencies = [...new Set(rows.map((row) => row.currency))].sort();

  return (
    <>
      <PageHead title="Outstanding" description="What clients still owe on tax invoices, by days past due." />
      {currencies.length ? (
        <div className="stack" style={{ marginBottom: 16 }}>
          {currencies.map((currency) => (
            <Ageing key={currency} currency={currency} rows={rows.filter((row) => row.currency === currency)} />
          ))}
        </div>
      ) : null}
      <Grid
        name="Outstanding"
        rows={rows}
        rowId={(row) => `${row.companyId}-${row.currency}`}
        columns={COLUMNS}
        placeholder="Search client"
        filters={currencies.length > 1 ? [{ key: "currency", label: "Currency" }] : []}
        onOpen={(row) => router.push(`/companies/${row.companyId}`)}
        totals={(shown) => <CurrencyTotals rows={shown} columns={[["Total", (row) => row.total]]} />}
        empty={["hourglass", "Nothing is outstanding", "Every tax invoice is paid or credited in full."]}
      />
    </>
  );
}

function Ageing({ currency, rows }: { currency: string; rows: OutstandingRow[] }) {
  const sums = BUCKETS.map((_, index) => rows.reduce((sum, row) => sum + row.buckets[index], 0));
  const total = sums.reduce((sum, value) => sum + value, 0);
  const most = Math.max(...sums, 1);
  return (
    <Panel title={`Total outstanding in ${currency}: ${moneyIn(total, currency)}`}>
      <div className="hb">
        {BUCKETS.map((label, index) => (
          <div key={label}>
            <span className="trunc">{label}</span>
            <div className="bar">
              {sums[index] > 0 ? <i style={{ width: `${(sums[index] / most) * 100}%`, background: `var(--c${index === 0 ? 1 : Math.min(index + 2, 5)})` }} /> : null}
            </div>
            <b className="num strong">{moneyIn(sums[index], currency)}</b>
          </div>
        ))}
      </div>
    </Panel>
  );
}
