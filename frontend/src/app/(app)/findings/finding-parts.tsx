"use client";

import { useState } from "react";
import { Cell, Due } from "@/components/data";
import { FormOverlay, Section, SelectInput, TextInput, useFormModel } from "@/components/fields";
import { Grid, type GridColumn } from "@/components/grid";
import { ConfirmBox, Overlay, useToast } from "@/components/overlay";
import { Button, Pill } from "@/components/ui";
import type { SaveResult } from "@/lib/api";
import { formatDate, plural } from "@/lib/format";
import type { AuditFindings, FindingLine, FindingStatus } from "@/lib/scheduling-types";
import { addFinding, changeFinding, closeAudit, closeFindings, loadFindings, moveFinding, remindFindings } from "./actions";
import { checkFinding, dueFor, findingState, findingValues, severityOptions, type FindingValues } from "./finding-model";

function FindingForm({ audit, finding, onClose, onSaved }: { audit: AuditFindings; finding: FindingLine | null; onClose: () => void; onSaved: (message: string) => void }) {
  const form = useFormModel<FindingValues>(findingValues(audit, finding), (values) => checkFinding(values, audit));
  return (
    <FormOverlay
      form={form}
      title={finding ? "Edit finding" : "Add finding"}
      description={`${audit.auditNumber}, ${audit.schemeName}. The full text stays on the portal.`}
      submitLabel={finding ? "Save changes" : "Add finding"}
      onClose={onClose}
      onSubmit={() => form.submit((values) => (finding ? changeFinding(finding.id, values) : addFinding(audit.auditId, values)), onSaved)}
    >
      <Section>
        <TextInput form={form} name="reference" label="Portal reference" required />
        <SelectInput
          form={form}
          name="severity"
          label="Severity"
          required
          options={severityOptions(audit, finding)}
          onPick={(severity) => {
            const dueOn = dueFor(audit, severity);
            form.patch(dueOn ? { severity, dueOn } : { severity });
          }}
        />
        <TextInput form={form} name="title" label="Short title" required span={12} />
        <TextInput form={form} name="dueOn" type="date" label="Due date" required min={audit.publishedOn ?? undefined} hint="Set from the severity. Change it if the portal differs." />
      </Section>
    </FormOverlay>
  );
}

type Dialog = { kind: "form"; audit: AuditFindings; finding: FindingLine | null } | { kind: "portal"; finding: FindingLine } | { kind: "many"; ids: string[]; done: () => void };

/** The dialogs for findings, and what the menu of each row does. Shared by the list of all findings and the page of one audit. */
export function useFindingDialogs() {
  const toast = useToast();
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const close = () => setDialog(null);

  async function run(action: Promise<SaveResult>, done?: () => void) {
    const result = await action;
    toast(result.ok ? result.message : result.error, !result.ok);
    if (result.ok) done?.();
  }

  /** Opens the form. From the list of all findings the audit has to be read first. */
  async function open(audit: AuditFindings | string, finding: FindingLine | null = null) {
    if (typeof audit !== "string") {
      setDialog({ kind: "form", audit, finding });
      return;
    }
    const loaded = await loadFindings(audit);
    if (loaded.ok) setDialog({ kind: "form", audit: loaded.data, finding });
    else toast(loaded.error, true);
  }

  const move = (finding: FindingLine, status: FindingStatus) => void run(moveFinding(finding.id, status));
  return {
    open,
    rowActions: (finding: FindingLine, audit?: AuditFindings) => [
      { label: "Open on portal", icon: "external-link", onSelect: () => setDialog({ kind: "portal", finding }) },
      finding.canChange && finding.status === "Open" && { label: "Mark as submitted", icon: "send", onSelect: () => move(finding, "Submitted") },
      finding.canChange && finding.status !== "Closed" && { label: "Mark as closed", icon: "check", onSelect: () => move(finding, "Closed") },
      finding.canChange && finding.status === "Closed" && { label: "Open again", icon: "rotate-ccw", onSelect: () => move(finding, "Open") },
      finding.canChange && { label: "Edit", icon: "pencil", onSelect: () => void open(audit ?? finding.auditId, finding) },
    ],
    bulk: [
      { label: "Mark as closed", icon: "check", onRun: (ids: string[], done: () => void) => setDialog({ kind: "many", ids, done }) },
      { label: "Send reminder", icon: "bell", onRun: (ids: string[], done: () => void) => void run(remindFindings(ids), done) },
    ],
    element: !dialog ? null : dialog.kind === "form" ? (
      <FindingForm
        audit={dialog.audit}
        finding={dialog.finding}
        onClose={close}
        onSaved={(message) => {
          close();
          toast(message);
        }}
      />
    ) : dialog.kind === "portal" ? (
      <Overlay title="Open on the portal" size="sm" onClose={close} footer={<Button onClick={close}>Close</Button>}>
        <div className="bd">
          <p className="soft">The full finding and the factory’s response are on the portal. Sign in there with your own account.</p>
          <p style={{ marginTop: 12 }}>
            <a href={dialog.finding.link} target="_blank" rel="noopener noreferrer">
              {dialog.finding.reference}
            </a>
          </p>
        </div>
      </Overlay>
    ) : (
      <ConfirmBox
        title={`Close ${plural(dialog.ids.length, "finding")}?`}
        description="Only do this when the portal shows them as closed."
        confirmLabel="Close findings"
        onConfirm={() => run(closeFindings(dialog.ids), dialog.done)}
        onClose={close}
      />
    ),
  };
}

const SEGMENTS = [
  { label: "All" },
  { label: "Open", test: (row: FindingLine) => row.status === "Open" },
  { label: "Submitted", test: (row: FindingLine) => row.status === "Submitted" },
  { label: "Overdue", test: (row: FindingLine) => row.overdue },
  { label: "Closed", test: (row: FindingLine) => row.status === "Closed" },
];

const CLIENT: GridColumn<FindingLine>[] = [
  { key: "client", label: "Client", value: (row) => row.companyName, render: (row) => <div className="nw"><Cell title={row.companyName} sub={row.auditNumber} /></div> },
  { key: "facility", label: "Facility", hidden: true, value: (row) => row.facilityName },
  { key: "audit", label: "Audit", hidden: true, value: (row) => row.auditNumber },
];

const columns = (inAudit: boolean): GridColumn<FindingLine>[] => [
  { key: "title", label: "Finding", value: (row) => `${row.title} ${row.reference}`, render: (row) => <Cell title={row.title} sub={row.reference} /> },
  ...(inAudit ? [] : CLIENT),
  { key: "severity", label: "Severity", value: (row) => row.severity, render: (row) => <Pill>{row.severity}</Pill> },
  { key: "raised", label: "Raised", value: (row) => row.raisedOn, render: (row) => <span className="num nw">{formatDate(row.raisedOn)}</span> },
  { key: "due", label: "Due", value: (row) => row.dueOn, render: (row) => <Due date={row.dueOn} done={row.status === "Closed"} /> },
  { key: "status", label: "Status", value: findingState, render: (row) => <Pill>{findingState(row)}</Pill> },
  { key: "closed", label: "Closed", hidden: true, value: (row) => row.closedOn ?? "", render: (row) => (row.closedOn ? <span className="num nw">{formatDate(row.closedOn)}</span> : null) },
];

/** Titles, due dates and status. With an audit given, only its findings. */
export function FindingsGrid({
  items,
  audit,
  dialogs,
  canBulk,
  onOpen,
}: {
  items: FindingLine[];
  audit?: AuditFindings;
  dialogs: ReturnType<typeof useFindingDialogs>;
  canBulk?: boolean;
  onOpen?: (row: FindingLine) => void;
}) {
  return (
    <Grid
      name="Findings"
      rows={items}
      rowId={(row) => row.id}
      columns={columns(Boolean(audit))}
      placeholder="Search title, reference or client"
      sort={["due", 1]}
      segments={SEGMENTS}
      filters={[{ key: "severity", label: "Severity" }, ...(audit ? [] : [{ key: "client", label: "Client" }])]}
      bulk={canBulk ? dialogs.bulk : undefined}
      onOpen={onOpen}
      actions={(row) => dialogs.rowActions(row, audit)}
      empty={["flag", "No findings", "Add them from the portal once the report is released."]}
    />
  );
}

/** The findings of one audit: the buttons for the top of its page, the list and the dialogs. */
export function useFindings(audit: AuditFindings | null) {
  const toast = useToast();
  const dialogs = useFindingDialogs();
  const [closing, setClosing] = useState(false);
  const open = audit?.items.filter((finding) => finding.status !== "Closed").length ?? 0;
  return {
    actions: audit ? (
      <>
        {audit.can.add ? <Button onClick={() => void dialogs.open(audit)}>Add finding</Button> : null}
        {audit.can.close ? (
          <Button kind="p" disabled={open > 0} title={open ? "Findings are still open" : undefined} onClick={() => setClosing(true)}>
            Close audit
          </Button>
        ) : null}
      </>
    ) : null,
    panel: audit ? <FindingsGrid items={audit.items} audit={audit} dialogs={dialogs} /> : null,
    element:
      audit && closing ? (
        <ConfirmBox
          title={`Close ${audit.auditNumber}?`}
          description={`${audit.items.length ? "All findings are closed" : "No findings were recorded"}. This is final: nothing can be added or changed afterwards.`}
          confirmLabel="Close audit"
          onConfirm={async () => {
            const result = await closeAudit(audit.auditId, audit.auditNumber);
            toast(result.ok ? result.message : result.error, !result.ok);
          }}
          onClose={() => setClosing(false)}
        />
      ) : (
        dialogs.element
      ),
  };
}
