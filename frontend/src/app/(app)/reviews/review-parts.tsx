"use client";

import { useState } from "react";
import { FileInput, FormOverlay, Section, SelectInput, TextArea, TextInput, useFormModel } from "@/components/fields";
import { ConfirmBox, useToast } from "@/components/overlay";
import { Button, DescriptionList, Empty, Icon, Note, Panel, Pill } from "@/components/ui";
import { downloadFile } from "@/lib/download";
import { formatDate, plural } from "@/lib/format";
import type { AuditReview } from "@/lib/scheduling-types";
import { metres } from "../visits/visit-model";
import { approveReview, returnReview, saveReference, sendForReview } from "./actions";
import { REVIEW_LABELS, checkReference, referenceValues, type ReferenceValues } from "./review-model";

type Saved = (message: string) => void;
type FormProps = { audit: AuditReview; onClose: () => void; onSaved: Saved };

/** The reference as a link to the record on the portal. Nothing when there is none yet. */
export function PortalLink({ portal }: { portal: AuditReview["portal"] }) {
  return portal.reference && portal.link ? (
    <a href={portal.link} target="_blank" rel="noopener noreferrer">
      {portal.reference}
    </a>
  ) : null;
}

function ReferenceForm({ audit, onClose, onSaved }: FormProps) {
  const form = useFormModel<ReferenceValues>(referenceValues(audit), checkReference);
  return (
    <FormOverlay
      form={form}
      title="Portal reference"
      description={`From ${audit.portal.portalName}. Do not enter portal passwords here.`}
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

type SendValues = { reviewerId: string; file: File | null; note: string };

function SendForm({ audit, onClose, onSaved }: FormProps) {
  const form = useFormModel<SendValues>({ reviewerId: audit.reviewers.length === 1 ? audit.reviewers[0].id : "", file: null, note: "" }, (values) =>
    values.reviewerId ? {} : ({ reviewerId: "Choose the Reviewer." } as Record<string, string>),
  );

  function data(values: SendValues): FormData {
    const body = new FormData();
    body.set("reviewerId", values.reviewerId);
    body.set("note", values.note.trim());
    if (values.file) body.set("file", values.file);
    return body;
  }

  return (
    <FormOverlay
      form={form}
      title="Send for internal review"
      description={audit.portal.reference ?? undefined}
      submitLabel="Send for review"
      onClose={onClose}
      onSubmit={() => form.submit((values) => sendForReview(audit.auditId, data(values)), onSaved)}
    >
      <Section>
        {audit.reviewers.length ? null : (
          <div style={{ gridColumn: "1 / -1" }}>
            <Note kind="warn">There is no Reviewer who can take this audit. Ask an Admin to add one.</Note>
          </div>
        )}
        <SelectInput form={form} name="reviewerId" label="Reviewer" required span={12} options={audit.reviewers.map((reviewer) => ({ value: reviewer.id, label: reviewer.name }))} />
        <FileInput form={form} name="file" label="Draft report" optional span={12} help="PDF, JPG or PNG, up to 10 MB" />
        <TextArea form={form} name="note" label="Note to the reviewer" optional span={12} />
      </Section>
    </FormOverlay>
  );
}

function ApproveForm({ audit, checks, onClose, onSaved }: FormProps & { checks: number[] }) {
  const form = useFormModel({ comments: "" });
  return (
    <FormOverlay
      form={form}
      title="Approve this audit?"
      description="It can then be submitted on the portal."
      submitLabel="Approve"
      onClose={onClose}
      onSubmit={() => form.submit((values) => approveReview(audit.auditId, checks, values.comments), onSaved)}
    >
      <Section>
        <TextArea form={form} name="comments" label="Comments" optional span={12} />
      </Section>
    </FormOverlay>
  );
}

/**
 * The portal reference and the review of one audit: the ticked checks, the buttons for the top of
 * the page, and the dialogs. Shared by the audit page of the office and the auditor's own page.
 */
export function useReview(audit: AuditReview | null, showReview?: () => void) {
  const toast = useToast();
  const [dialog, setDialog] = useState<"reference" | "send" | "approve" | "return" | null>(null);
  const [ticked, setTicked] = useState<number[]>([]);
  const close = () => setDialog(null);
  const saved: Saved = (message) => {
    close();
    setTicked([]);
    toast(message);
  };

  function approve() {
    if (!audit) return;
    if (ticked.length < audit.checks.length) {
      showReview?.();
      toast("Tick every quality check before approving.", true);
      return;
    }
    setDialog("approve");
  }

  const decide = audit?.can.decide ? (
    <>
      <Button onClick={() => setDialog("return")}>Return to auditor</Button>
      <Button kind="p" onClick={approve}>
        Approve
      </Button>
    </>
  ) : null;

  return {
    ticked,
    tick: (index: number) => setTicked((current) => (current.includes(index) ? current.filter((i) => i !== index) : [...current, index])),
    decide,
    actions: audit ? (
      <>
        {audit.can.editReference ? (
          <Button kind={audit.portal.reference ? "" : "p"} onClick={() => setDialog("reference")}>
            {audit.portal.reference ? "Edit portal reference" : "Add portal reference"}
          </Button>
        ) : null}
        {audit.can.send ? (
          <Button kind="p" onClick={() => setDialog("send")}>
            Send for review
          </Button>
        ) : null}
        {decide}
      </>
    ) : null,
    element: !audit ? null : dialog === "reference" ? (
      <ReferenceForm audit={audit} onClose={close} onSaved={saved} />
    ) : dialog === "send" ? (
      <SendForm audit={audit} onClose={close} onSaved={saved} />
    ) : dialog === "approve" ? (
      <ApproveForm audit={audit} checks={ticked} onClose={close} onSaved={saved} />
    ) : dialog === "return" ? (
      <ConfirmBox
        title="Return to the auditor?"
        description="They correct the record on the portal and send it again."
        confirmLabel="Return audit"
        reasonLabel="What needs to change"
        onConfirm={async (reason) => {
          const result = await returnReview(audit.auditId, reason);
          toast(result.ok ? result.message : result.error, !result.ok);
        }}
        onClose={close}
      />
    ) : null,
  };
}

function DraftLink({ audit, fileName }: { audit: AuditReview; fileName: string }) {
  const toast = useToast();
  return (
    <button
      type="button"
      className="lk"
      onClick={async () => {
        const failure = await downloadFile(`/reviews/${audit.auditId}/draft`, {}, fileName);
        if (failure) toast(failure, true);
      }}
    >
      {fileName}
    </button>
  );
}

/** The quality check, what to look out for, and where the review stands. */
export function ReviewPanels({ audit, model }: { audit: AuditReview; model: ReturnType<typeof useReview> }) {
  const { review, can, portal } = audit;
  if (!review) {
    return (
      <div className="pn">
        <Empty icon="clipboard-check" title="Not sent for review yet" description="The auditor sends it after fieldwork, before portal submission." />
      </div>
    );
  }

  const approved = review.status === "Approved";
  return (
    <div className="stack">
      {can.ownAudit ? <Note kind="bad">You carried out this audit, so another Reviewer must decide.</Note> : null}
      <div className="cols">
        <div className="c7">
          <Panel
            title="Quality check"
            description={can.decide ? `Check the record on ${portal.portalName} or the draft report, then decide.` : undefined}
            footer={can.decide ? model.decide : undefined}
          >
            {can.decide ? (
              <div className="stack">
                {audit.checks.map((check, index) => (
                  <label key={check} className="opt">
                    <input type="checkbox" checked={model.ticked.includes(index)} onChange={() => model.tick(index)} />
                    <span>{check}</span>
                  </label>
                ))}
              </div>
            ) : (
              audit.checks.map((check) => (
                <div key={check} className="row" style={{ minHeight: 34 }}>
                  <span className={approved ? "ok-t" : "muted"}>
                    <Icon name={approved ? "circle-check" : "circle-dashed"} />
                  </span>
                  {check}
                </div>
              ))
            )}
          </Panel>
        </div>
        <div className="c5 stack">
          {audit.distanceMetres !== null ? (
            <Note kind="bad" icon="map-pin">
              The check-in was {metres(audit.distanceMetres)} from the facility pin. {can.decide ? "Ask the auditor why." : ""}
            </Note>
          ) : null}
          {audit.manualReason ? (
            <Note kind="warn" icon="hand">
              The visit was confirmed by hand: {audit.manualReason}
            </Note>
          ) : null}
          <Panel title="Review">
            <DescriptionList
              one
              items={[
                ["Status", <Pill key="s">{REVIEW_LABELS[review.status]}</Pill>],
                ["Sent", `${formatDate(review.sentAt)} by ${review.sentBy}`],
                ["Reviewer", review.reviewerName],
                ["Times returned", plural(review.timesReturned, "time")],
                ...(review.note ? ([["Note to the reviewer", review.note]] as [string, React.ReactNode][]) : []),
                ...(review.decidedAt ? ([["Decided", formatDate(review.decidedAt)]] as [string, React.ReactNode][]) : []),
                ...(review.comments ? ([[review.status === "Returned" ? "What needs to change" : "Comments", review.comments]] as [string, React.ReactNode][]) : []),
                ["Portal record", <PortalLink key="p" portal={portal} />],
                ["Draft report", review.draftFileName ? <DraftLink key="d" audit={audit} fileName={review.draftFileName} /> : <span className="muted">Not attached</span>],
              ]}
            />
          </Panel>
        </div>
      </div>
    </div>
  );
}
