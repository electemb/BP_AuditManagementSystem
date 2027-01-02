"use client";

import { useRouter } from "next/navigation";
import { useState, useTransition } from "react";
import { Cell } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { Overlay, useToast } from "@/components/overlay";
import { PeriodFilter } from "@/components/period";
import { Button, DescriptionList, Note, PageHead, Who } from "@/components/ui";
import type { AuditLog, AuditLogEntry } from "@/lib/admin-types";
import { formatDateTime, todayIso } from "@/lib/format";
import { checkLog } from "./actions";

const COLUMNS: GridColumn<AuditLogEntry>[] = [
  { key: "at", label: "Time", value: (row) => row.occurredAt, render: (row) => <span className="num nw">{formatDateTime(row.occurredAt)}</span> },
  { key: "person", label: "Person", value: (row) => row.person, render: (row) => <Who name={row.person} sub={row.role ?? undefined} /> },
  { key: "role", label: "Role", hidden: true, value: (row) => row.role ?? "None" },
  { key: "action", label: "Action", value: (row) => row.action, render: (row) => <span className="tag">{row.action}</span> },
  { key: "record", label: "Record", value: (row) => `${row.entityName} ${row.entityType}`, render: (row) => <Cell title={row.entityName} sub={row.entityType} /> },
  { key: "detail", label: "What happened", value: (row) => [row.detail, row.reason].filter(Boolean).join(" "), render: (row) => <Cell title={row.detail ?? row.action} sub={row.reason} /> },
  { key: "ip", label: "IP address", value: (row) => row.ipAddress ?? "", render: (row) => <span className="num">{row.ipAddress}</span> },
];

/** Every change, sign-in, export and file view (SRS NFR-SEC-08). */
export function LogScreen({ log }: { log: AuditLog }) {
  const router = useRouter();
  const toast = useToast();
  const [viewing, setViewing] = useState<AuditLogEntry | null>(null);
  const [broken, setBroken] = useState<string | null>(null);
  const [checking, startCheck] = useTransition();
  return (
    <>
      <PageHead
        title="Audit log"
        description="Every change, approval, sign-in, export and file view. Entries cannot be edited."
        actions={
          <Button
            icon="shield-check"
            disabled={checking}
            onClick={() =>
              startCheck(async () => {
                const result = await checkLog();
                const bad = !result.ok || result.data.brokenAt !== null;
                setBroken(result.ok && bad ? result.message : null);
                toast(result.ok ? result.message : result.error, bad);
              })
            }
          >
            {checking ? "Checking" : "Check the log"}
          </Button>
        }
      />
      <div className="stack">
        {broken ? <Note kind="bad">{broken}</Note> : <Note icon="link">Each entry is chained to the one before it, so a removed or altered entry shows up. Secret audit dates are never written here.</Note>}
        <PeriodFilter key={`${log.from}${log.to}`} from={log.from} to={log.to} max={todayIso()} onApply={(from, to) => router.push(`/audit-log?from=${from}&to=${to}`)} />
        {log.truncated ? <Note kind="warn">Only the newest {log.items.length.toLocaleString("en-IN")} entries of this period are shown. Choose a shorter period to see the rest.</Note> : null}
        <Grid
          name="Audit log"
          pageSize={25}
          rows={log.items}
          rowId={(row) => row.id}
          columns={COLUMNS}
          placeholder="Search person, record or action"
          sort={["at", -1]}
          filters={[
            { key: "action", label: "Action" },
            { key: "role", label: "Role" },
            { key: "person", label: "Person" },
          ]}
          onOpen={setViewing}
          empty={["scroll-text", "Nothing in this period", "Choose other dates."]}
        />
      </div>
      {viewing ? (
        <Overlay drawer title={viewing.detail ?? viewing.action} description={formatDateTime(viewing.occurredAt)} onClose={() => setViewing(null)} footer={<Button onClick={() => setViewing(null)}>Close</Button>}>
          <div className="bd">
            <DescriptionList
              one
              items={[
                ["Person", viewing.person],
                ["Role", viewing.role ?? "None"],
                ["Action", viewing.action],
                ["Record", `${viewing.entityName} (${viewing.entityType})`],
                ["IP address", viewing.ipAddress ?? "Not recorded"],
                ...(viewing.reason ? ([["Reason", viewing.reason]] as [string, string][]) : []),
                ["Entry", viewing.number === null ? "Kept in the sign-in list" : viewing.number],
              ]}
            />
          </div>
        </Overlay>
      ) : null}
    </>
  );
}
