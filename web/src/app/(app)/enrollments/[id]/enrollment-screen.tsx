"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Muted } from "@/components/data";
import { ConfirmBox, useToast } from "@/components/overlay";
import { Button, DescriptionList, Empty, Icon, LinkButton, Note, PageHead, Panel, Pill } from "@/components/ui";
import type { ClientOptions, ClientRights, Enrollment, EnrollmentStatus, KycDocument } from "@/lib/client-types";
import { formatDate } from "@/lib/format";
import { downloadKycFile } from "../../companies/company-forms";
import { CONSENT_LABELS, SOURCE_LABELS, STATUS_LABELS } from "../application-model";
import { startResearch } from "../../research/actions";
import { statusLabel } from "../../research/research-model";
import { EnrollmentDialogs, useEnrollmentMoves, type EnrollmentDialog, type EnrollmentLookups } from "../enrollment-dialogs";

const PATH: EnrollmentStatus[] = ["Draft", "Submitted", "UnderResearch", "Approved"];

/** What comes after the research. Each is shown as not started until its module records something. */
const LATER_STEPS = ["Audit"];

export function EnrollmentScreen({
  enrollment,
  options,
  lookups,
  rights,
}: {
  enrollment: Enrollment;
  options: ClientOptions;
  lookups: EnrollmentLookups;
  rights: ClientRights;
}) {
  const [dialog, setDialog] = useState<EnrollmentDialog | null>(null);
  const [opening, setOpening] = useState<KycDocument | null>(null);
  const moves = useEnrollmentMoves();
  const toast = useToast();
  const router = useRouter();
  const [starting, setStarting] = useState(false);
  const summary = enrollment.summary;
  const research = enrollment.research;
  const quotation = enrollment.quotation;

  async function beginResearch() {
    setStarting(true);
    const result = await startResearch(summary.id);
    setStarting(false);
    toast(result.ok ? result.message : result.error, !result.ok);
    if (result.ok) router.push(`/research/${result.data}`);
  }
  const period = [enrollment.preferredFrom, enrollment.preferredTo].filter(Boolean).map((date) => formatDate(date!));

  return (
    <>
      <PageHead
        title={summary.number}
        crumbs={[["Enrollments", "/enrollments"]]}
        description={
          <>
            <Link href={`/companies/${summary.companyId}`}>{enrollment.companyLegalName}</Link> <Pill>{STATUS_LABELS[summary.status]}</Pill>
          </>
        }
        actions={
          <>
            {rights.update ? (
              <Button icon="pencil" onClick={() => setDialog({ kind: "edit", enrollment: summary })}>
                Edit
              </Button>
            ) : null}
            {rights.remove ? (
              <Button kind="d" icon="trash-2" onClick={() => setDialog({ kind: "delete", enrollment: summary })}>
                Delete
              </Button>
            ) : null}
            {rights.update && summary.status === "Draft" ? (
              <Button kind="p" onClick={() => void moves.submit(summary)}>
                Submit enrollment
              </Button>
            ) : null}
            {rights.startResearch && summary.status === "Submitted" ? (
              <Button kind="p" disabled={starting} aria-busy={starting} onClick={() => void beginResearch()}>
                Start research
              </Button>
            ) : null}
            {rights.quote && summary.status === "Approved" && !quotation ? (
              <LinkButton kind="p" icon="file-text" href={`/quotations/new?enrollment=${summary.id}`}>
                Create quotation
              </LinkButton>
            ) : null}
          </>
        }
      />
      <div className="stack">
        <section className="pn">
          <Lifecycle status={summary.status} heldFrom={enrollment.statusBeforeHold} />
        </section>
        {summary.status === "OnHold" ? (
          <Note kind="warn">
            This enrollment is on hold. {enrollment.holdReason}
            {rights.update ? (
              <div style={{ marginTop: 8 }}>
                <Button small icon="play" onClick={() => void moves.resume(summary)}>
                  Resume
                </Button>
              </div>
            ) : null}
          </Note>
        ) : null}
        <div className="cols">
          <div className="c8 stack">
            <Panel title="Application">
              <DescriptionList
                items={[
                  ["Scheme", summary.schemeName],
                  ["Facility", <Link key="facility" href={`/facilities/${summary.facilityId}`}>{summary.facilityName}</Link>],
                  ["Paying party", enrollment.payingCompanyName],
                  ["Submitted", summary.submittedOn ? formatDate(summary.submittedOn) : "Not yet"],
                  ["Came from", SOURCE_LABELS[summary.source]],
                  ["Owner", summary.ownerName],
                  ["Workers", <span key="workers" className="num">{enrollment.workers}</span>],
                  ["Processes", enrollment.processes.join(", ")],
                  [enrollment.portalIdLabel, enrollment.portalIdValue ? <span className="num">{enrollment.portalIdValue}</span> : <Muted>Not registered</Muted>],
                  ...(period.length ? ([["Preferred period", period.join(" to ")]] as [string, string][]) : []),
                  ...(enrollment.lastAuditOn ? ([["Last audit on this scheme", formatDate(enrollment.lastAuditOn)]] as [string, string][]) : []),
                  ...(enrollment.buyerName ? ([["Buyer or brand asking for it", enrollment.buyerName]] as [string, string][]) : []),
                  ...(enrollment.reportNeededBy ? ([["Report needed by", formatDate(enrollment.reportNeededBy)]] as [string, string][]) : []),
                  ["Scope notes", summary.scopeNotes],
                ]}
              />
            </Panel>
            <Panel title="KYC documents" raw={enrollment.kycDocuments.length > 0}>
              {enrollment.kycDocuments.length ? (
                <div className="li">
                  {enrollment.kycDocuments.map((document) => (
                    <div key={document.id}>
                      <Icon name="file-text" />
                      <span className="cell">
                        <b>{document.type}</b>
                        <small>{document.expiresOn ? `Expires ${formatDate(document.expiresOn)}` : "No expiry"}</small>
                      </span>
                      <Pill>{document.status}</Pill>
                      {enrollment.canOpenKyc ? (
                        <button type="button" className="ib" aria-label={`Open ${document.type}`} title={`Open ${document.type}`} onClick={() => setOpening(document)}>
                          <Icon name="eye" />
                        </button>
                      ) : null}
                    </div>
                  ))}
                </div>
              ) : (
                <Empty icon="file-text" title="No documents yet" description="Upload them from the company page." />
              )}
            </Panel>
          </div>
          <div className="c4 stack">
            <Panel title="What happens next">
              <div className="stack t">
                <div className="row" style={{ minHeight: 34 }}>
                  <span className="sp">
                    {research?.canOpen ? (
                      <Link className="lk" href={`/research/${research.id}`}>
                        Client research
                      </Link>
                    ) : (
                      "Client research"
                    )}
                  </span>
                  {research ? <Pill>{statusLabel(research.status, "Open")}</Pill> : <span className="muted small">Not started</span>}
                </div>
                <div className="row" style={{ minHeight: 34 }}>
                  <span className="sp">
                    {quotation ? (
                      <Link className="lk" href={`/quotations/${quotation.id}`}>
                        Quotation {quotation.number}
                      </Link>
                    ) : (
                      "Quotation"
                    )}
                  </span>
                  {quotation ? <Pill>{quotation.status}</Pill> : <span className="muted small">Not started</span>}
                </div>
                {LATER_STEPS.map((step) => (
                  <div key={step} className="row" style={{ minHeight: 34 }}>
                    <span className="sp">{step}</span>
                    <span className="muted small">Not started</span>
                  </div>
                ))}
              </div>
            </Panel>
            <Panel title="Consent">
              {enrollment.consents.length ? (
                <div className="stack t">
                  {latestByPurpose(enrollment).map((consent) => (
                    <div key={consent.id} className="row" style={{ minHeight: 34 }}>
                      <span className="sp">{CONSENT_LABELS[consent.purpose]}</span>
                      <Pill>Granted</Pill>
                    </div>
                  ))}
                </div>
              ) : (
                <p className="muted">None recorded.</p>
              )}
            </Panel>
          </div>
        </div>
      </div>
      <EnrollmentDialogs
        dialog={dialog}
        options={options}
        lookups={lookups}
        onDialog={setDialog}
        onClose={() => setDialog(null)}
        afterDelete="/enrollments"
      />
      {opening ? (
        <ConfirmBox
          title={`Open ${opening.type}`}
          description="KYC documents open with a reason. The view is recorded in the audit log."
          reasonLabel="Reason for opening"
          confirmLabel="Open document"
          onClose={() => setOpening(null)}
          onConfirm={async (reason) => {
            const message = await downloadKycFile(summary.companyId, opening, reason);
            toast(message ?? `${opening.fileName} downloaded`, Boolean(message));
          }}
        />
      ) : null}
    </>
  );
}

/** The newest consent for each purpose. The API sends them newest first. */
function latestByPurpose(enrollment: Enrollment) {
  return enrollment.consents.filter((consent, index, all) => all.findIndex((other) => other.purpose === consent.purpose) === index);
}

/** Draft, Submitted, Under research, then the decision. A hold keeps its place on the line. */
function Lifecycle({ status, heldFrom }: { status: EnrollmentStatus; heldFrom: EnrollmentStatus | null }) {
  const rejected = status === "Rejected";
  const current = rejected ? 3 : PATH.indexOf(status === "OnHold" ? (heldFrom ?? "Submitted") : status);
  const decided = status === "Approved" || rejected;
  return (
    <ol className="life">
      {PATH.map((step, index) => {
        const done = index < current || (decided && index === 3);
        const label = index === 3 && rejected ? STATUS_LABELS.Rejected : STATUS_LABELS[step];
        return (
          <li key={step} className={done ? "done" : index === current ? "now" : ""} aria-current={index === current ? "step" : undefined}>
            <i>{done ? <Icon name={rejected && index === 3 ? "x" : "check"} /> : null}</i>
            {label}
          </li>
        );
      })}
    </ol>
  );
}
