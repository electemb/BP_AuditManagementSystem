"use client";

import { useState } from "react";
import { Cell } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { useToast } from "@/components/overlay";
import { Button, Empty, Icon, Panel, Pill } from "@/components/ui";
import type { Auditor, AuditorOptions, CvEntry, CvKind, PastAudit, Qualification } from "@/lib/auditor-types";
import { downloadFile } from "@/lib/download";
import { formatDate } from "@/lib/format";
import { CvForm, PastAuditForm, QualificationForm, RemoveCv, RemoveQualification } from "./auditor-dialogs";
import { CV, QUALIFICATION_LABELS, cvHeadline } from "./auditor-model";

// The parts of an auditor's record that the office and the auditor both keep: scheme
// qualifications, the CV and the audit history. What each may change is passed in.

const QUALIFICATION_TONES = { Valid: "ok", Expiring: "warn", Expired: "bad" } as const;

const HISTORY_COLUMNS: GridColumn<PastAudit>[] = [
  { key: "date", label: "Date", value: (row) => row.auditedOn, render: (row) => formatDate(row.auditedOn) },
  { key: "client", label: "Client", value: (row) => row.client, render: (row) => <Cell title={row.client} sub="Before joining" /> },
  { key: "scheme", label: "Scheme", value: (row) => row.schemeName },
  { key: "role", label: "Role", value: (row) => row.role },
  { key: "days", label: "Man-days", value: (row) => row.manDays, right: true },
  { key: "findings", label: "Findings", value: () => "Not recorded", render: () => <span className="muted">Not recorded</span>, right: true, noSort: true },
  { key: "status", label: "Status", value: () => "Completed", render: () => <Pill>Completed</Pill>, noSort: true },
];

/** Opens a file kept with the auditor, and says so when it cannot be opened. */
function useAuditorFile(auditorId: string) {
  const toast = useToast();
  return async (path: string, name: string | null) => {
    const message = await downloadFile(`/auditors/${auditorId}/${path}`, {}, name ?? "document");
    if (message) toast(message, true);
  };
}

type RecordDialog =
  | { kind: "cv"; part: CvKind; entry?: CvEntry }
  | { kind: "removeCv"; entry: CvEntry }
  | { kind: "qualification"; qualification?: Qualification }
  | { kind: "removeQualification"; qualification: Qualification };

/**
 * Scheme qualifications, then education, training, certifications and experience.
 * An auditor adds a qualification of their own; changing or removing one is for the office.
 */
export function QualificationsAndCv({
  auditor,
  options,
  canAdd,
  canChange,
  mine = false,
}: {
  auditor: Auditor;
  options: AuditorOptions;
  /** May add a qualification, and add, change and remove CV entries. */
  canAdd: boolean;
  /** May also change and remove a qualification. */
  canChange: boolean;
  mine?: boolean;
}) {
  const toast = useToast();
  const openFile = useAuditorFile(auditor.id);
  const [dialog, setDialog] = useState<RecordDialog | null>(null);
  const close = () => setDialog(null);
  const saved = (message: string) => {
    setDialog(null);
    toast(message);
  };

  const cvPanel = (kind: CvKind) => {
    const part = CV[kind];
    const entries = auditor.cv.filter((entry) => entry.kind === kind);
    return (
      <Panel
        title={part.title}
        raw
        right={
          canAdd ? (
            <Button small icon="plus" onClick={() => setDialog({ kind: "cv", part: kind })}>
              Add
            </Button>
          ) : null
        }
      >
        {entries.length ? (
          <div className="li">
            {entries.map((entry) => {
              const [main, sub] = cvHeadline(entry);
              return (
                <div key={entry.id} style={{ flexWrap: "wrap" }}>
                  <Icon name={part.icon} />
                  <span className="cell">
                    <b>{main}</b>
                    <small>{sub}</small>
                    {entry.fileName ? (
                      <small>
                        <button type="button" className="lk" onClick={() => openFile(`cv/${entry.id}`, entry.fileName)}>
                          {entry.fileName}
                        </button>
                      </small>
                    ) : null}
                  </span>
                  {canAdd ? (
                    <>
                      <button type="button" className="ib" aria-label={`Edit ${main}`} title="Edit" onClick={() => setDialog({ kind: "cv", part: kind, entry })}>
                        <Icon name="pencil" />
                      </button>
                      <button type="button" className="ib" aria-label={`Remove ${main}`} title="Remove" onClick={() => setDialog({ kind: "removeCv", entry })}>
                        <Icon name="trash-2" />
                      </button>
                    </>
                  ) : null}
                </div>
              );
            })}
          </div>
        ) : (
          <Empty icon={part.icon} title="Nothing added" description="Add the full details with a certificate." />
        )}
      </Panel>
    );
  };

  return (
    <>
      <Panel
        title="Scheme qualifications"
        description="Work is offered only on schemes where the qualification covers the audit date."
        raw={auditor.qualifications.length > 0}
        right={
          canAdd ? (
            <Button small icon="plus" onClick={() => setDialog({ kind: "qualification" })}>
              Add qualification
            </Button>
          ) : null
        }
      >
        {auditor.qualifications.length ? (
          <div className="li">
            {auditor.qualifications.map((item) => (
              <div key={item.id} style={{ flexWrap: "wrap" }}>
                <Icon name="badge-check" />
                <span className="cell">
                  <b>{item.schemeName}</b>
                  <small>
                    <span className="num">{item.registrationNumber}</span>, {formatDate(item.validFrom)} to {formatDate(item.validTo)}
                  </small>
                </span>
                <Pill tone={QUALIFICATION_TONES[item.status]}>{QUALIFICATION_LABELS[item.status]}</Pill>
                {item.proofFileName ? (
                  <button
                    type="button"
                    className="ib"
                    aria-label={`Open the proof for ${item.schemeName}`}
                    title="Open proof"
                    onClick={() => openFile(`qualifications/${item.id}/file`, item.proofFileName)}
                  >
                    <Icon name="download" />
                  </button>
                ) : null}
                {canChange ? (
                  <>
                    <button type="button" className="ib" aria-label={`Edit ${item.schemeName}`} title="Edit" onClick={() => setDialog({ kind: "qualification", qualification: item })}>
                      <Icon name="pencil" />
                    </button>
                    <button
                      type="button"
                      className="ib"
                      aria-label={`Remove ${item.schemeName}`}
                      title="Remove"
                      onClick={() => setDialog({ kind: "removeQualification", qualification: item })}
                    >
                      <Icon name="trash-2" />
                    </button>
                  </>
                ) : null}
              </div>
            ))}
          </div>
        ) : (
          <p className="muted">{mine ? "No qualifications yet. You cannot be offered any audit." : "No qualifications yet. This auditor cannot be offered any audit."}</p>
        )}
      </Panel>
      <div className="cols">
        <div className="c6 stack">
          {cvPanel("Education")}
          {cvPanel("Training")}
        </div>
        <div className="c6 stack">
          {cvPanel("Certification")}
          {cvPanel("Experience")}
        </div>
      </div>

      {dialog?.kind === "cv" ? <CvForm auditor={auditor} kind={dialog.part} entry={dialog.entry} options={options} onClose={close} onSaved={saved} /> : null}
      {dialog?.kind === "removeCv" ? <RemoveCv auditor={auditor} entry={dialog.entry} onClose={close} /> : null}
      {dialog?.kind === "qualification" ? <QualificationForm auditor={auditor} qualification={dialog.qualification} options={options} onClose={close} onSaved={saved} /> : null}
      {dialog?.kind === "removeQualification" ? <RemoveQualification auditor={auditor} qualification={dialog.qualification} onClose={close} /> : null}
    </>
  );
}

/**
 * What the auditor has audited. Audits done through this system join the history once visits
 * are recorded; until then it holds the ones done before joining.
 */
export function AuditHistory({ auditor, options, canAdd }: { auditor: Auditor; options: AuditorOptions; canAdd: boolean }) {
  const toast = useToast();
  const openFile = useAuditorFile(auditor.id);
  const [adding, setAdding] = useState(false);
  const history = auditor.pastAudits;
  const lastAudit = history[0];
  return (
    <div>
      <div className="kpis">
        <div className="kpi">
          <span>Audits done</span>
          <b>{history.length}</b>
          <small>{history.length} before joining</small>
        </div>
        <div className="kpi">
          <span>Man-days</span>
          <b>{history.reduce((sum, item) => sum + item.manDays, 0)}</b>
          <small>On site</small>
        </div>
        <div className="kpi">
          <span>Clients</span>
          <b>{new Set(history.map((item) => item.client)).size}</b>
          <small>Different companies</small>
        </div>
        <div className="kpi">
          <span>Last audit</span>
          <b>{lastAudit ? <span style={{ fontSize: 20 }}>{formatDate(lastAudit.auditedOn)}</span> : "None"}</b>
          <small>{lastAudit?.client ?? ""}</small>
        </div>
      </div>
      <div className="row" style={{ justifyContent: "space-between", marginBottom: 10 }}>
        <h2 style={{ fontSize: 16 }}>Audit history</h2>
        {canAdd ? (
          <Button small icon="plus" onClick={() => setAdding(true)}>
            Add earlier audit
          </Button>
        ) : null}
      </div>
      <Grid
        name="Audit history"
        rows={history}
        rowId={(row) => row.id}
        columns={HISTORY_COLUMNS}
        placeholder="Search client or audit"
        sort={["date", -1]}
        filters={[{ key: "scheme", label: "Scheme" }]}
        actions={(row) => [row.proofFileName ? { label: "Open proof", icon: "eye", onSelect: () => openFile(`past-audits/${row.id}`, row.proofFileName) } : false]}
        empty={["clipboard-list", "No audits yet", "Audits appear here after check-in. Add the ones done before joining."]}
      />
      {adding ? (
        <PastAuditForm
          auditor={auditor}
          options={options}
          onClose={() => setAdding(false)}
          onSaved={(message) => {
            setAdding(false);
            toast(message);
          }}
        />
      ) : null}
    </div>
  );
}
