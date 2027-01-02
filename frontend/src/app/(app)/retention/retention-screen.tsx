"use client";

import { useState } from "react";
import { FormOverlay, RadioCards, Section, SelectInput, TextInput, useFormModel } from "@/components/fields";
import { Grid, type GridColumn } from "@/components/grid";
import { useToast } from "@/components/overlay";
import { Note, PageHead } from "@/components/ui";
import type { RetentionList, RetentionPolicy } from "@/lib/admin-types";
import { formatDate } from "@/lib/format";
import { savePeriod, type RetentionValues } from "./actions";

/** What each kind covers, and the day its period starts on. */
const KINDS: Record<string, [name: string, from: string]> = {
  AuditRecords: ["Audit records", "From the day the audit was closed or cancelled, if nothing is owed"],
  AuditLog: ["Audit log", "From the day of the entry"],
  GpsCheckIns: ["GPS check-in points", "From the check-in"],
  KycDocuments: ["KYC documents", "From the upload, once the client asks for no more audits"],
  LeadContacts: ["Contacts of leads", "From the last change to the lead"],
  AuditorBankDetails: ["Auditor bank details", "From the day the auditor left"],
  ConsentRecords: ["Consent records", "From the day it was given or withdrawn, once the client asks for no more audits"],
};
const period = (row: RetentionPolicy) => `${row.keepFor} ${row.unit.toLowerCase().slice(0, row.keepFor === 1 ? -1 : undefined)}`;
const nameOf = (row: RetentionPolicy) => KINDS[row.kind]?.[0] ?? row.kind;

const COLUMNS: GridColumn<RetentionPolicy>[] = [
  { key: "kind", label: "Record", value: nameOf, render: (row) => <b className="strong">{nameOf(row)}</b> },
  { key: "from", label: "Counted", value: (row) => KINDS[row.kind]?.[1] ?? "" },
  { key: "period", label: "Kept for", value: period, render: (row) => <span className="nw">{period(row)}</span> },
  { key: "action", label: "Then", value: (row) => row.action },
  { key: "last", label: "Last run", value: (row) => row.lastRunOn ?? "", render: (row) => (row.lastRunOn ? <span className="num nw">{formatDate(row.lastRunOn)}</span> : <span className="muted">Never</span>) },
  {
    key: "removed",
    label: "Removed last run",
    right: true,
    value: (row) => row.lastRemoved ?? "",
    render: (row) => (row.lastRunOn && row.lastRemoved === null ? <span className="bad-t">Failed</span> : <span className="num">{row.lastRemoved ?? ""}</span>),
  },
];

const ACTIONS = {
  Delete: { value: "Delete", label: "Delete", sub: "Remove the record" },
  Anonymise: { value: "Anonymise", label: "Anonymise", sub: "Keep it without personal data" },
};

function PeriodForm({ policy, onClose, onSaved }: { policy: RetentionPolicy; onClose: () => void; onSaved: (message: string) => void }) {
  const form = useFormModel<RetentionValues>({ keepFor: String(policy.keepFor), unit: policy.unit, action: policy.action }, (values): Record<string, string> =>
    /^[1-9]\d{0,2}$/.test(values.keepFor.trim()) ? {} : { keepFor: "Enter a whole number." },
  );
  return (
    <FormOverlay form={form} title={nameOf(policy)} description={KINDS[policy.kind]?.[1]} submitLabel="Save period" onClose={onClose} onSubmit={() => form.submit((values) => savePeriod(policy.id, values), onSaved)}>
      <Section>
        <TextInput form={form} name="keepFor" label="Keep for" required numeric />
        <SelectInput form={form} name="unit" label="Unit" required placeholder={null} options={["Months", "Years"]} />
        <RadioCards form={form} name="action" label="When the period ends" required options={policy.actions.map((action) => ACTIONS[action])} />
      </Section>
    </FormOverlay>
  );
}

/** How long each kind of record is kept (SRS NFR-PII-06). */
export function RetentionScreen({ list }: { list: RetentionList }) {
  const toast = useToast();
  const [editing, setEditing] = useState<RetentionPolicy | null>(null);
  return (
    <>
      <PageHead title="Retention" description="How long each kind of record is kept. A nightly job applies these rules." />
      <div className="stack">
        <Note kind="warn">
          Confirm these periods with legal counsel for India and the EU before go-live.
          {list.jobEnabled ? "" : " The nightly job is switched off until then, so nothing is removed. It is switched on in the settings of the server."}
        </Note>
        <Grid
          name="Retention"
          rows={list.items}
          rowId={(row) => row.id}
          columns={COLUMNS}
          placeholder="Search record"
          onOpen={setEditing}
          actions={(row) => [{ label: "Change period", icon: "pencil", onSelect: () => setEditing(row) }]}
        />
      </div>
      {editing ? (
        <PeriodForm
          policy={editing}
          onClose={() => setEditing(null)}
          onSaved={(message) => {
            toast(message);
            setEditing(null);
          }}
        />
      ) : null}
    </>
  );
}
