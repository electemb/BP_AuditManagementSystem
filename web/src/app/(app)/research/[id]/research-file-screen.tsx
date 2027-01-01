"use client";

import Link from "next/link";
import { useState } from "react";
import { FileInput, FormOverlay, RadioCards, Section, TextArea, TextInput, useFormModel } from "@/components/fields";
import { ConfirmBox, useToast } from "@/components/overlay";
import { Button, DescriptionList, Icon, Note, PageHead, Panel, Pill, type Tone } from "@/components/ui";
import type { ResearchCheck, ResearchFile } from "@/lib/client-types";
import { downloadFile } from "@/lib/download";
import { formatDate } from "@/lib/format";
import { decideResearch, recordCheck, returnResearch } from "../actions";
import {
  CHECK_FILE_HELP,
  DECISION_LABELS,
  checkCheck,
  checkDecision,
  checkFormData,
  decisionVerb,
  isWebAddress,
  statusLabel,
  type CheckInput,
  type DecisionInput,
} from "../research-model";

type Dialog = { kind: "check"; check: ResearchCheck } | { kind: "decide" } | { kind: "return" };

const SEVERITY_TONES: Record<string, Tone | undefined> = { None: "ok", Low: "info" };

/** One research file: the six checks, the risk they add up to, and the decision (SRS FR-RES-01 to 04). */
export function ResearchFileScreen({ file, today }: { file: ResearchFile; today: string }) {
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const toast = useToast();
  const summary = file.summary;
  const done = summary.checksDone ?? 0;
  const risk = summary.risk ?? "Pending";
  const decided = summary.status !== "Open" && summary.status !== "AwaitingApproval";
  const close = () => setDialog(null);
  const saved = (message: string) => {
    close();
    toast(message);
  };

  return (
    <>
      <PageHead
        title={`Research: ${summary.companyName}`}
        crumbs={[["Client research", "/research"]]}
        description={
          <>
            <Link href={`/enrollments/${summary.enrollmentId}`}>{summary.enrollmentNumber}</Link> <Pill>{statusLabel(summary.status, "In progress")}</Pill>
          </>
        }
        actions={
          file.canEdit ? (
            <Button
              kind="p"
              disabled={done < summary.checksTotal}
              title={done < summary.checksTotal ? "Finish all six checks first" : undefined}
              onClick={() => setDialog({ kind: "decide" })}
            >
              Record decision
            </Button>
          ) : file.canApprove ? (
            <>
              <Button onClick={() => setDialog({ kind: "return" })}>Return to Operations</Button>
              <Button kind="p" onClick={() => setDialog({ kind: "decide" })}>
                Decide
              </Button>
            </>
          ) : null
        }
      />
      <div className="stack">
        {file.enrollmentOnHold ? <Note kind="warn">The enrollment is on hold, so this research is paused. Resume the enrollment to continue.</Note> : null}
        {summary.status === "AwaitingApproval" ? (
          <Note kind="warn">A high finding was recorded, so a Reviewer must approve the decision.</Note>
        ) : null}
        {summary.status === "Open" && file.returnReason ? <Note kind="warn">The Reviewer returned this research. {file.returnReason}</Note> : null}
        <div className="cols">
          <div className="c8">
            <Panel title="Checks" description={`${done} of ${summary.checksTotal} done`} raw>
              <div className="li">
                {file.checks.map((check) => (
                  <CheckRow key={check.category} fileId={summary.id} check={check} canEdit={file.canEdit} onEdit={() => setDialog({ kind: "check", check })} />
                ))}
              </div>
            </Panel>
          </div>
          <div className="c4 stack">
            <Panel title="Risk rating">
              <div className="row">
                <b className="sp" style={{ fontSize: 24 }}>
                  {risk}
                </b>
                <Pill tone={risk === "Low" ? "ok" : undefined}>{risk}</Pill>
              </div>
              <p className="muted" style={{ marginTop: 8 }}>
                Set by the most serious finding. High needs Reviewer approval.
              </p>
            </Panel>
            <Panel title="Decision">
              {summary.status === "Open" ? (
                <p className="muted">Finish the checks, then choose Go, Go with conditions or No-go.</p>
              ) : (
                <DescriptionList
                  one
                  items={[
                    ["Decision", <Pill key="decision">{statusLabel(summary.status, "In progress")}</Pill>],
                    ...(!decided && file.decision ? ([["Proposed", DECISION_LABELS[file.decision]]] as [string, string][]) : []),
                    ...(file.conditions ? ([["Conditions", file.conditions]] as [string, string][]) : []),
                    ...(file.reason ? ([["Reason", file.reason]] as [string, string][]) : []),
                    ["Recorded by", file.recordedByName],
                    ...(file.approvedByName ? ([["Approved by", file.approvedByName]] as [string, string][]) : []),
                    ["Date", summary.decidedOn ? formatDate(summary.decidedOn) : "Waiting"],
                  ]}
                />
              )}
            </Panel>
            <Panel title="Client">
              <DescriptionList
                one
                items={[
                  ["Company", <Link key="company" href={`/companies/${summary.companyId}`}>{file.companyLegalName}</Link>],
                  ["Scheme", summary.schemeName],
                  ["Facility", file.facilityName],
                ]}
              />
            </Panel>
          </div>
        </div>
      </div>
      {dialog?.kind === "check" ? <CheckForm fileId={summary.id} check={dialog.check} today={today} onClose={close} onSaved={saved} /> : null}
      {dialog?.kind === "decide" ? <DecisionForm file={file} onClose={close} onSaved={saved} /> : null}
      {dialog?.kind === "return" ? (
        <ConfirmBox
          title="Return to Operations?"
          description="They can update the checks and send it again."
          reasonLabel="What needs more work"
          confirmLabel="Return"
          onClose={close}
          onConfirm={async (reason) => {
            const result = await returnResearch(summary.id, reason);
            toast(result.ok ? result.message : result.error, !result.ok);
          }}
        />
      ) : null}
    </>
  );
}

function CheckRow({ fileId, check, canEdit, onEdit }: { fileId: string; check: ResearchCheck; canEdit: boolean; onEdit: () => void }) {
  const toast = useToast();
  const open = async () => {
    const message = await downloadFile(`/research/${fileId}/checks/${check.category}/file`, {}, check.fileName ?? "document");
    toast(message ?? `${check.fileName} downloaded`, Boolean(message));
  };
  return (
    <div style={{ alignItems: "flex-start", flexWrap: "wrap" }}>
      <span className={`av ${check.severity ? "a4" : ""}`}>
        <Icon name={check.severity ? "check" : "circle-dashed"} />
      </span>
      <span className="cell" style={{ flex: "1 1 260px" }}>
        <b>{check.label}</b>
        {check.severity ? (
          <>
            <span className="soft">{check.finding}</span>
            <small>
              {check.source && isWebAddress(check.source) ? (
                <a href={check.source} target="_blank" rel="noopener noreferrer">
                  {check.source.replace(/^https?:\/\//i, "")}
                </a>
              ) : (
                check.source
              )}
              . Checked {formatDate(check.checkedOn)}
              {check.checkedByName ? ` by ${check.checkedByName}` : ""}
              {check.fileName ? (
                <>
                  {". "}
                  <button type="button" className="lk" onClick={() => void open()}>
                    {check.fileName}
                  </button>
                </>
              ) : null}
            </small>
          </>
        ) : (
          <small>Not checked yet</small>
        )}
      </span>
      {check.severity ? <Pill tone={SEVERITY_TONES[check.severity]}>{check.severity}</Pill> : null}
      {canEdit ? (
        <Button small onClick={onEdit}>
          {check.severity ? "Edit" : "Record check"}
        </Button>
      ) : null}
    </div>
  );
}

function CheckForm({
  fileId,
  check,
  today,
  onClose,
  onSaved,
}: {
  fileId: string;
  check: ResearchCheck;
  today: string;
  onClose: () => void;
  onSaved: (message: string) => void;
}) {
  const form = useFormModel<CheckInput>(
    { source: check.source ?? "", checkedOn: check.checkedOn ?? today, severity: check.severity ?? "", finding: check.finding ?? "", file: null },
    (values) => checkCheck(values, today),
  );
  return (
    <FormOverlay
      form={form}
      title={check.label}
      submitLabel="Save check"
      onClose={onClose}
      onSubmit={() => form.submit((values) => recordCheck(fileId, check.category, checkFormData(values)), onSaved)}
    >
      <Section>
        <TextInput form={form} name="source" label="Source" required span={8} placeholder="https:// or document name" />
        <TextInput form={form} name="checkedOn" type="date" label="Date checked" required span={4} max={today} />
        <RadioCards form={form} name="severity" label="Severity" required options={["None", "Low", "Medium", "High"].map((value) => ({ value, label: value }))} />
        <TextArea form={form} name="finding" label="What you found" required />
        <FileInput form={form} name="file" label="Supporting document" optional help={CHECK_FILE_HELP} current={check.fileName ?? undefined} />
      </Section>
    </FormOverlay>
  );
}

function DecisionForm({ file, onClose, onSaved }: { file: ResearchFile; onClose: () => void; onSaved: (message: string) => void }) {
  // The Reviewer starts from what Operations proposed and may change it.
  const form = useFormModel<DecisionInput>(
    { decision: file.decision ?? "", conditions: file.conditions ?? "", reason: file.reason ?? "" },
    checkDecision,
  );
  return (
    <FormOverlay
      form={form}
      title="Record decision"
      description={`Risk rating: ${file.summary.risk ?? "Pending"}`}
      submitLabel={decisionVerb(file)}
      onClose={onClose}
      onSubmit={() => form.submit((values) => decideResearch(file.summary.id, values), onSaved)}
    >
      <Section>
        <RadioCards
          form={form}
          name="decision"
          label="Decision"
          required
          options={[
            { value: "Go", label: DECISION_LABELS.Go, sub: "Sales can quote" },
            { value: "GoWithConditions", label: DECISION_LABELS.GoWithConditions, sub: "Sales can quote once these are agreed" },
            { value: "NoGo", label: DECISION_LABELS.NoGo, sub: "Closes the enrollment" },
          ]}
        />
        {form.values.decision === "GoWithConditions" ? <TextArea form={form} name="conditions" label="Conditions" required /> : null}
        {form.values.decision === "NoGo" ? <TextArea form={form} name="reason" label="Reason" required /> : null}
      </Section>
    </FormOverlay>
  );
}
