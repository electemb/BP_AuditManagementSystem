"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { FormOverlay, Section, SelectInput, useFormModel } from "@/components/fields";
import { Button, PageHead } from "@/components/ui";
import { addDays, plural } from "@/lib/format";
import type { FindingList } from "@/lib/scheduling-types";
import { FindingsGrid, useFindingDialogs } from "./finding-parts";

function AuditPicker({ audits, onClose, onPick }: { audits: FindingList["audits"]; onClose: () => void; onPick: (auditId: string) => void }) {
  const form = useFormModel({ auditId: "" }, (values) => (values.auditId ? {} : ({ auditId: "Choose the audit." } as Record<string, string>)));
  return (
    <FormOverlay
      form={form}
      title="Which audit is this for?"
      submitLabel="Continue"
      onClose={onClose}
      onSubmit={() => form.submit(async ({ auditId }) => ({ ok: true as const, message: "", data: auditId }), (_, auditId) => onPick(auditId))}
    >
      <Section>
        <SelectInput
          form={form}
          name="auditId"
          label="Audit"
          required
          span={12}
          options={audits.map((audit) => ({ value: audit.auditId, label: `${audit.number}, ${audit.facilityName}, ${audit.companyName}` }))}
          hint={audits.length ? undefined : "No audit has a released report and is still open."}
        />
      </Section>
    </FormOverlay>
  );
}

/** Every finding that is followed until the portal shows it as closed (SRS FR-NC-01 and 04). */
export function FindingsScreen({ list }: { list: FindingList }) {
  const router = useRouter();
  const dialogs = useFindingDialogs();
  const [picking, setPicking] = useState(false);
  const { items, today } = list;
  const closed = items.filter((finding) => finding.status === "Closed");
  const open = items.filter((finding) => finding.status !== "Closed");
  const overdue = open.filter((finding) => finding.overdue).length;
  const week = addDays(today, 7);
  const onTime = closed.filter((finding) => finding.closedOn && finding.closedOn <= finding.dueOn).length;
  const figures: [label: string, value: React.ReactNode, sub: string, tone?: string][] = [
    ["Open", open.length, `Across ${plural(new Set(open.map((finding) => finding.auditId)).size, "audit")}`],
    ["Overdue", overdue, "Past the due date", overdue ? "dn" : ""],
    ["Due in 7 days", open.filter((finding) => finding.dueOn >= today && finding.dueOn <= week).length, "Today included"],
    ["Closed on time", closed.length ? `${Math.round((onTime / closed.length) * 100)}%` : "None yet", `Of ${closed.length} closed`],
  ];

  return (
    <>
      <PageHead
        title="Findings"
        description="Titles, due dates and status only. Factories respond on the portal."
        actions={
          list.canUpdate ? (
            <Button kind="p" icon="plus" onClick={() => setPicking(true)}>
              Add finding
            </Button>
          ) : null
        }
      />
      <div className="kpis">
        {figures.map(([label, value, sub, tone]) => (
          <div key={label} className="kpi">
            <span>{label}</span>
            <b className="num">{value}</b>
            <small className={tone}>{sub}</small>
          </div>
        ))}
      </div>
      <FindingsGrid items={items} dialogs={dialogs} canBulk={list.canUpdate} onOpen={(row) => router.push(`/audits/${row.auditId}?tab=findings`)} />
      {picking ? (
        <AuditPicker
          audits={list.audits}
          onClose={() => setPicking(false)}
          onPick={(auditId) => {
            setPicking(false);
            void dialogs.open(auditId);
          }}
        />
      ) : (
        dialogs.element
      )}
    </>
  );
}
