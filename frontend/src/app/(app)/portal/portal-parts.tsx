"use client";

import { useState } from "react";
import { Timeline } from "@/components/data";
import { FileInput, FormOverlay, RadioCards, Section, TextArea, TextInput, useFormModel } from "@/components/fields";
import { LinkBox } from "@/components/link-box";
import { ConfirmBox, useToast } from "@/components/overlay";
import { Button, DescriptionList, Empty, Note, Panel } from "@/components/ui";
import { downloadFile } from "@/lib/download";
import { formatDate, formatDateTime, plural } from "@/lib/format";
import type { AuditPortal } from "@/lib/scheduling-types";
import { newReportLink, recordSubmission, releaseReport, saveReference, updateStage } from "./actions";
import {
  checkReference,
  checkRelease,
  checkStage,
  checkSubmission,
  referenceValues,
  reportLink,
  subjectOf,
  type PortalSubject,
  type ReferenceValues,
  type ReleaseValues,
  type StageValues,
  type SubmissionValues,
} from "./portal-model";

type Saved = (message: string, token: string | null) => void;

/** The reference as a link to the record on the portal. Nothing when there is none yet. */
export function PortalLink({ portal }: { portal: { reference: string | null; link: string | null } }) {
  return portal.reference && portal.link ? (
    <a href={portal.link} target="_blank" rel="noopener noreferrer">
      {portal.reference}
    </a>
  ) : null;
}

export function ReferenceForm({ audit, onClose, onSaved }: { audit: PortalSubject; onClose: () => void; onSaved: Saved }) {
  const form = useFormModel<ReferenceValues>(referenceValues(audit), checkReference);
  return (
    <FormOverlay
      form={form}
      title="Portal reference"
      description={`From ${audit.portalName}. Do not enter portal passwords here.`}
      submitLabel="Save reference"
      onClose={onClose}
      onSubmit={() => form.submit((values) => saveReference(audit.auditId, values), onSaved)}
    >
      <Section>
        <TextInput form={form} name="reference" label="Reference" required span={12} />
        <TextInput form={form} name="link" label="Link to the record" required span={12} />
      </Section>
    </FormOverlay>
  );
}

export function StageForm({ audit, onClose, onSaved }: { audit: PortalSubject; onClose: () => void; onSaved: Saved }) {
  const next = (audit.stage ?? 0) + 1;
  const form = useFormModel<StageValues>({ stage: String(next), reachedOn: audit.today }, (values) => checkStage(values, audit.today));
  return (
    <FormOverlay
      form={form}
      title="Update portal stage"
      description={audit.reference ?? undefined}
      submitLabel="Save stage"
      onClose={onClose}
      onSubmit={() => form.submit((values) => updateStage(audit.auditId, values), onSaved)}
    >
      <Section>
        <RadioCards form={form} name="stage" label="Stage" required options={audit.stages.map((label, index) => ({ value: String(index), label })).slice(next)} />
        <TextInput form={form} name="reachedOn" type="date" label="Date reached" required max={audit.today} span={12} />
      </Section>
    </FormOverlay>
  );
}

function SubmissionForm({ audit, onClose, onSaved }: { audit: AuditPortal; onClose: () => void; onSaved: Saved }) {
  const form = useFormModel<SubmissionValues>({ submittedOn: audit.today, note: "" }, (values) => checkSubmission(values, audit));
  return (
    <FormOverlay
      form={form}
      title="Record portal submission"
      description={audit.reference ?? undefined}
      submitLabel="Record submission"
      onClose={onClose}
      onSubmit={() => form.submit((values) => recordSubmission(audit.auditId, values), onSaved)}
    >
      <Section>
        <TextInput form={form} name="submittedOn" type="date" label="Submitted on" required min={audit.firstDay ?? undefined} max={audit.today} span={12} />
        <TextArea form={form} name="note" label="Notes" optional span={12} />
      </Section>
    </FormOverlay>
  );
}

function ReleaseForm({ audit, onClose, onSaved }: { audit: AuditPortal; onClose: () => void; onSaved: Saved }) {
  const form = useFormModel<ReleaseValues>({ method: audit.storesReport ? "SecureLink" : "PortalNotice", publishedOn: audit.today, file: null }, (values) =>
    checkRelease(values, audit),
  );
  const notice = { value: "PortalNotice", label: "Portal notice", sub: `Tell them it is on ${audit.portalName}` };

  function data(values: ReleaseValues): FormData {
    const body = new FormData();
    body.set("method", values.method);
    body.set("publishedOn", values.publishedOn);
    if (values.method === "SecureLink" && values.file) body.set("file", values.file);
    return body;
  }

  return (
    <FormOverlay
      form={form}
      title="Release the report"
      description="Sales can see it from then on. Email is not set up yet, so tell the client yourself."
      submitLabel="Release report"
      onClose={onClose}
      onSubmit={() => form.submit((values) => releaseReport(audit.auditId, data(values)), onSaved)}
    >
      <Section>
        <RadioCards
          form={form}
          name="method"
          label="How the client gets it"
          options={audit.storesReport ? [{ value: "SecureLink", label: "Secure link", sub: "To the stored copy, expires in 14 days" }, notice] : [notice]}
        />
        <TextInput form={form} name="publishedOn" type="date" label="Published on portal" required min={audit.submittedOn ?? undefined} max={audit.today} span={12} />
        {form.values.method === "SecureLink" ? <FileInput form={form} name="file" label="Portal report" required span={12} help="PDF, JPG or PNG, up to 10 MB" /> : null}
        {audit.storesReport ? null : (
          <div style={{ gridColumn: "1 / -1" }}>
            <Note>{audit.schemeName} terms do not allow a stored copy of the report.</Note>
          </div>
        )}
      </Section>
    </FormOverlay>
  );
}

type PortalDialog = "reference" | "stage" | "submission" | "release" | "link";

/**
 * The portal record of one audit: the buttons for the top of the page, and the dialogs. Shared by
 * the audit page of the office and the auditor's own page.
 */
export function usePortal(audit: AuditPortal | null) {
  const toast = useToast();
  const [dialog, setDialog] = useState<PortalDialog | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const close = () => setDialog(null);
  const saved: Saved = (message, made) => {
    close();
    setToken(made);
    toast(message);
  };

  return {
    open: setDialog,
    actions: audit ? (
      <>
        {audit.can.editReference ? (
          <Button kind={audit.reference ? "" : "p"} onClick={() => setDialog("reference")}>
            {audit.reference ? "Edit portal reference" : "Add portal reference"}
          </Button>
        ) : null}
        {audit.can.submit ? (
          <Button kind="p" onClick={() => setDialog("submission")}>
            Record portal submission
          </Button>
        ) : null}
        {audit.can.release ? (
          <Button kind="p" onClick={() => setDialog("release")}>
            Release report
          </Button>
        ) : null}
      </>
    ) : null,
    element: !audit ? null : token ? (
      <LinkBox
        title="Link to the report"
        description="The client opens it without an account and downloads the report. It works for 14 days."
        label="Report link"
        url={reportLink(token)}
        onClose={() => setToken(null)}
      />
    ) : dialog === "reference" ? (
      <ReferenceForm audit={subjectOf(audit)} onClose={close} onSaved={saved} />
    ) : dialog === "stage" ? (
      <StageForm audit={subjectOf(audit)} onClose={close} onSaved={saved} />
    ) : dialog === "submission" ? (
      <SubmissionForm audit={audit} onClose={close} onSaved={saved} />
    ) : dialog === "release" ? (
      <ReleaseForm audit={audit} onClose={close} onSaved={saved} />
    ) : dialog === "link" ? (
      <ConfirmBox
        title="Make a new link for the client?"
        description="The link you sent before stops working."
        confirmLabel="Make link"
        onConfirm={async () => {
          const result = await newReportLink(audit.auditId);
          if (result.ok) setToken(result.data);
          else toast(result.error, true);
        }}
        onClose={close}
      />
    ) : null,
  };
}

function ReportLink({ audit, fileName }: { audit: AuditPortal; fileName: string }) {
  const toast = useToast();
  return (
    <button
      type="button"
      className="lk"
      onClick={async () => {
        const failure = await downloadFile(`/portal/${audit.auditId}/report`, {}, fileName);
        if (failure) toast(failure, true);
      }}
    >
      {fileName}
    </button>
  );
}

const day = (date: string | null) => (date ? formatDate(date) : <span className="muted">Not yet</span>);

/** The stages on the portal with the day each was reached, and the record itself. */
export function PortalPanels({ audit, model }: { audit: AuditPortal; model: ReturnType<typeof usePortal> }) {
  if (!audit.reference) {
    return (
      <div className="pn">
        <Empty icon="monitor-check" title="Not on the portal yet" description="The reference is added after fieldwork.">
          {audit.can.editReference ? (
            <Button kind="p" onClick={() => model.open("reference")}>
              Add portal reference
            </Button>
          ) : null}
        </Empty>
      </div>
    );
  }

  const released: [string, React.ReactNode][] = audit.releasedThrough
    ? [
        ["Given to the client", audit.releasedThrough === "SecureLink" ? "By secure link" : "By portal notice"],
        ...(audit.linkExpiresAt ? ([["Client link", `Works until ${formatDateTime(audit.linkExpiresAt)}`]] as [string, React.ReactNode][]) : []),
      ]
    : [];
  return (
    <div className="cols">
      <div className="c7">
        <Panel
          title={`Stage on ${audit.portalName}`}
          right={
            audit.can.updateStage ? (
              <Button small onClick={() => model.open("stage")}>
                Update stage
              </Button>
            ) : null
          }
        >
          <Timeline
            items={audit.stages.map((stage, index) => ({
              id: `${index}`,
              title: stage.name,
              icon: stage.reached ? "check" : "circle-dashed",
              meta: stage.reachedOn ? formatDate(stage.reachedOn) : stage.reached ? "Done" : "Not reached",
            }))}
          />
        </Panel>
      </div>
      <div className="c5 stack">
        {audit.lateDays !== null ? (
          <Note kind="warn" icon="clock-alert">
            No update for {plural(audit.lateDays, "day")}. The limit for {audit.schemeName} is {audit.lateAfterDays}.
          </Note>
        ) : null}
        <Panel
          title="Record"
          right={
            audit.can.newLink ? (
              <Button small onClick={() => model.open("link")}>
                New client link
              </Button>
            ) : null
          }
        >
          <DescriptionList
            one
            items={[
              ["Reference", <span key="r" className="num">{audit.reference}</span>],
              [
                "Link",
                <a key="l" href={audit.link ?? undefined} target="_blank" rel="noopener noreferrer">
                  Open on {audit.portalName}
                </a>,
              ],
              ["Submitted", day(audit.submittedOn)],
              ["Published", day(audit.publishedOn)],
              ["Last update", day(audit.lastUpdateOn)],
              [
                "Stored report",
                audit.reportFileName ? (
                  <ReportLink key="f" audit={audit} fileName={audit.reportFileName} />
                ) : (
                  <span className="muted">{!audit.storesReport ? "Not allowed by the scheme" : audit.releasedThrough ? "Not stored" : "Not yet"}</span>
                ),
              ],
              ...released,
            ]}
          />
        </Panel>
      </div>
    </div>
  );
}
