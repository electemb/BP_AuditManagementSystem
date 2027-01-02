"use client";

import Link from "next/link";
import { useState } from "react";
import { AuditDate } from "@/components/audit-date";
import { Masked, Tabs, Timeline } from "@/components/data";
import { Avatar, Button, DescriptionList, Empty, Icon, LinkButton, Note, PageHead, Panel, Pill } from "@/components/ui";
import { formatDate, formatDateTime, money, plural } from "@/lib/format";
import type { AuditDetail, AuditFindings, AuditPortal, AuditReview, AuditStatus, AuditVisit, LinkedRecord } from "@/lib/scheduling-types";
import { COMMUNICATION_LABELS, rangeText } from "../../allocation/allocation-model";
import { revealContact } from "../../companies/actions";
import { useFindings } from "../../findings/finding-parts";
import { PortalLink, PortalPanels, usePortal } from "../../portal/portal-parts";
import { PROFORMA_LABELS } from "../../proformas/billing-model";
import { DECISION_LABELS } from "../../research/research-model";
import { ReviewPanels, useReview } from "../../reviews/review-parts";
import { AUDIT_STATUS_LABELS, metres } from "../../visits/visit-model";
import { VisitPanels } from "../../visits/visit-panels";
import { useOfficeDialogs } from "../../visits/visit-parts";
import { useAuditDialogs } from "../audit-dialogs";
import { EVENT_LABELS, STAGES } from "../audit-model";

export type AuditTab = "overview" | "schedule" | "visit" | "portal" | "findings" | "review" | "history";

type Items = [label: string, value: React.ReactNode][];

/**
 * How far the audit has come, from payment to closure. A stage that this audit does without is drawn apart.
 * @param clean The report is released and no finding is recorded.
 */
function LifeRail({ status, reviewNeeded, clean }: { status: AuditStatus; reviewNeeded: boolean; clean: boolean }) {
  // A returned audit is back with the auditor, as it was after fieldwork.
  const at = STAGES.indexOf(AUDIT_STATUS_LABELS[status === "Returned" ? "FieldworkDone" : status]);
  const passed = (index: number) => index < at || status === "Closed";
  const skipped = (stage: string) => (stage === "Under review" && !reviewNeeded) || (stage === "Findings open" && clean);
  return (
    <section className="pn">
      <ol className="life">
        {STAGES.map((stage, index) => (
          <li key={stage} className={`${skipped(stage) ? "skip " : ""}${passed(index) ? "done" : index === at ? "now" : ""}`} aria-current={index === at ? "step" : undefined}>
            <i>{passed(index) ? <Icon name="check" /> : null}</i>
            {stage}
          </li>
        ))}
      </ol>
    </section>
  );
}

const typePill = (audit: AuditDetail) => (audit.communication ? <Pill>{COMMUNICATION_LABELS[audit.communication]}</Pill> : "Not set");

/** One audit: what it is, when and with whom, the visit, and everything that happened to it. */
export function AuditScreen({
  audit,
  visit,
  portal,
  findings,
  review,
  firstTab,
  canReveal,
}: {
  audit: AuditDetail;
  visit: AuditVisit | null;
  /** Null for a reader who may not see the portal record, or not yet. */
  portal: AuditPortal | null;
  /** Null until the report is released, and for a reader who may not see the portal record. */
  findings: AuditFindings | null;
  /** Null for a reader without access to the internal review. */
  review: AuditReview | null;
  firstTab: AuditTab;
  canReveal: boolean;
}) {
  const dialogs = useAuditDialogs();
  const office = useOfficeDialogs();
  const reviewed = review?.needed ?? false;
  const [tab, setTab] = useState<AuditTab>((firstTab === "visit" && !visit) || (firstTab === "portal" && !portal) || (firstTab === "findings" && !findings) || (firstTab === "review" && !reviewed) ? "overview" : firstTab);
  const tracking = usePortal(portal);
  const following = useFindings(findings);
  const reviewing = useReview(review, () => setTab("review"));
  const { can } = audit;
  const tabs: [AuditTab, string, number?][] = [
    ["overview", "Overview"],
    ["schedule", "Schedule and offers"],
    ...(visit ? ([["visit", "Visit"]] as [AuditTab, string][]) : []),
    ...(portal ? ([["portal", "Portal"]] as [AuditTab, string][]) : []),
    ...(findings ? ([["findings", "Findings", findings.items.length]] as [AuditTab, string, number][]) : []),
    ...(reviewed ? ([["review", "Internal review"]] as [AuditTab, string][]) : []),
    ["history", "History"],
  ];

  return (
    <>
      <PageHead
        title={audit.facility.name}
        description={
          <>
            {audit.number}, {audit.companyName} <Pill>{AUDIT_STATUS_LABELS[audit.status]}</Pill>
            {visit?.visit?.outside ? (
              <>
                {" "}
                <Pill tone="bad">{`Check-in outside ${metres(visit.radiusMetres)}`}</Pill>
              </>
            ) : null}
          </>
        }
        crumbs={[["All audits", "/audits"]]}
        actions={
          <>
            {can.allocate ? (
              <LinkButton kind="p" href={`/allocation/${audit.auditId}`}>
                Allocate
              </LinkButton>
            ) : null}
            {can.reassign ? <Button onClick={() => dialogs.reassign(audit)}>Reassign</Button> : null}
            {can.reschedule ? <Button onClick={() => dialogs.reschedule(audit)}>Reschedule</Button> : null}
            {visit?.can.confirm ? (
              <Button kind="p" onClick={() => office.manual(audit.auditId, audit.facility.name, audit.today)}>
                Confirm visit
              </Button>
            ) : null}
            {visit?.can.confirmFieldwork ? (
              <Button kind="p" onClick={() => office.fieldwork(audit.auditId)}>
                Confirm fieldwork done
              </Button>
            ) : null}
            {tracking.actions}
            {following.actions}
            {reviewing.actions}
          </>
        }
      />
      <div className="stack">
        {audit.status === "Cancelled" ? <Note kind="warn">This audit was cancelled. The reason is on the History tab.</Note> : <LifeRail status={audit.status} reviewNeeded={audit.reviewNeeded} clean={findings?.items.length === 0} />}
        <div>
          <Tabs value={tab} tabs={tabs} onChange={setTab} />
          {tab === "overview" ? <Overview audit={audit} portal={portal} review={review} canReveal={canReveal} /> : null}
          {tab === "schedule" ? <Schedule audit={audit} /> : null}
          {tab === "visit" && visit ? (
            <div className="stack">
              <VisitPanels audit={visit} office={office} />
            </div>
          ) : null}
          {tab === "portal" && portal ? <PortalPanels audit={portal} model={tracking} /> : null}
          {tab === "findings" ? following.panel : null}
          {tab === "review" && review ? <ReviewPanels audit={review} model={reviewing} /> : null}
          {tab === "history" ? <History audit={audit} /> : null}
        </div>
      </div>
      {dialogs.element}
      {office.element}
      {tracking.element}
      {following.element}
      {reviewing.element}
    </>
  );
}

function Overview({ audit, portal, review, canReveal }: { audit: AuditDetail; portal: AuditPortal | null; review: AuditReview | null; canReveal: boolean }) {
  const { facility, links, research } = audit;
  const range = rangeText(audit.date);
  const secret = audit.date.set && !audit.date.sealed && audit.communication !== "Announced" && (audit.status === "ReadyToSchedule" || audit.status === "Scheduled");
  const link = (record: LinkedRecord, path: string) => <Link href={`/${path}/${record.id}`}>{record.number}</Link>;
  const linked: Items = [
    ...(links.enrollment ? ([["Enrollment", link(links.enrollment, "enrollments")]] as Items) : []),
    ...(links.quotation ? ([["Quotation", link(links.quotation, "quotations")]] as Items) : []),
    ...(links.proforma
      ? ([
          [
            "Proforma",
            <span key="p" className="row wrap">
              {link(links.proforma, "proformas")}
              <Pill>{PROFORMA_LABELS[links.proforma.status as keyof typeof PROFORMA_LABELS]}</Pill>
            </span>,
          ],
        ] as Items)
      : []),
    ...(links.invoice ? ([["Tax invoice", link(links.invoice, "invoices")]] as Items) : []),
  ];

  return (
    <div className="cols">
      <div className="c8 stack">
        <Panel title="Audit">
          <DescriptionList
            items={[
              ["Scheme", audit.schemeName],
              ["Type", typePill(audit)],
              ["Audit date", <AuditDate key="d" date={audit.date} communication={audit.communication} status={audit.status} />],
              ...(range ? ([["Date range", range]] as Items) : []),
              ["Man-days", audit.manDays],
              [
                "Auditor",
                audit.auditorName ? (
                  <span key="a" className="row wrap">
                    {audit.auditorName}
                    {audit.auditorEmployment ? <Pill>{audit.auditorEmployment}</Pill> : null}
                  </span>
                ) : (
                  <span className="muted">Not assigned</span>
                ),
              ],
              ...(review?.needed ? ([["Reviewer", review.review?.reviewerName]] as Items) : []),
              ["Portal reference", portal ? portal.reference ? <PortalLink key="p" portal={portal} /> : null : "Shown after release"],
            ]}
          />
        </Panel>
        <Panel title="Facility">
          <DescriptionList
            items={[
              ["Facility", facility.linked ? <Link key="f" href={`/facilities/${facility.facilityId}`}>{facility.name}</Link> : facility.name],
              ["Company", facility.linked ? <Link key="c" href={`/companies/${facility.companyId}`}>{facility.companyLegalName}</Link> : facility.companyLegalName],
              ["Address", facility.address],
              ["Workers", facility.workers ? facility.workers.toLocaleString("en-IN") : null],
              ["Processes", facility.processes.join(", ")],
              ...(facility.contact
                ? ([
                    [
                      "Site contact",
                      <div key="s">
                        {facility.contact.name}
                        <br />
                        <Masked
                          value={facility.contact.phone}
                          label={`the phone number of ${facility.contact.name}`}
                          canReveal={canReveal}
                          onReveal={(reason) => revealContact(facility.companyId, facility.contact!.contactId, "phone", reason)}
                        />
                      </div>,
                    ],
                  ] as Items)
                : []),
            ]}
          />
          {secret ? (
            <div style={{ marginTop: 14 }}>
              <Note kind="warn" icon="lock">
                Secret date. Do not contact the site before check-in.
              </Note>
            </div>
          ) : null}
        </Panel>
      </div>
      <div className="c4 stack">
        {linked.length ? (
          <Panel title="Linked records">
            <DescriptionList one items={linked} />
          </Panel>
        ) : null}
        {research ? (
          <Panel title="Research">
            <DescriptionList
              one
              items={[
                ["Risk", <Pill key="r" tone={research.risk === "Low" ? "ok" : undefined}>{research.risk}</Pill>],
                ["Decision", research.decision ? DECISION_LABELS[research.decision as keyof typeof DECISION_LABELS] : "Open"],
                ...(research.conditions ? ([["Conditions", research.conditions]] as Items) : []),
              ]}
            />
          </Panel>
        ) : null}
      </div>
    </div>
  );
}

function Schedule({ audit }: { audit: AuditDetail }) {
  const range = rangeText(audit.date);
  return (
    <div className="cols">
      <div className="c5">
        <Panel title="Dates">
          <DescriptionList
            one
            items={[
              ["Type", typePill(audit)],
              ["First day on site", <AuditDate key="d" date={audit.date} communication={audit.communication} status={audit.status} />],
              ...(range ? ([["Date range", range]] as Items) : []),
              ...(audit.communication === "Announced" ? ([["Client confirmed", audit.clientConfirmed ? "Yes" : "Not yet"]] as Items) : []),
              ["Rescheduled", audit.timesRescheduled ? plural(audit.timesRescheduled, "time") : "Never"],
            ]}
          />
        </Panel>
      </div>
      <div className="c7">
        <Panel title="Offers" raw>
          {audit.offers?.length ? (
            <div className="li">
              {audit.offers.map((offer) => (
                <div key={offer.id}>
                  <Avatar name={offer.auditorName} size="sm" />
                  <span className="cell">
                    <b>{offer.auditorName}</b>
                    <small>
                      Sent {formatDate(offer.sentOn)}
                      {offer.reason ? `. ${offer.reason}` : ""}
                    </small>
                  </span>
                  {offer.fee ? <span className="num">{money(offer.fee)}</span> : null}
                  <Pill>{offer.status}</Pill>
                </div>
              ))}
            </div>
          ) : (
            <Empty
              icon="send"
              title={audit.offers ? "No offers yet" : "Offers are managed by Operations"}
              description={audit.offers ? "Allocate the audit to send the first one." : "The assigned auditor is shown on the Overview tab."}
            />
          )}
        </Panel>
      </div>
    </div>
  );
}

function History({ audit }: { audit: AuditDetail }) {
  const items = [...audit.history].reverse().map((step, index) => {
    const [title, icon] = EVENT_LABELS[step.kind];
    const sealed = (step.kind === "Rescheduled" || step.kind === "Reassigned") && step.detail === null;
    const text = [
      step.requestedBy ? `${step.kind === "Cancelled" ? "Cancelled" : "Requested"} by ${step.requestedBy}` : null,
      sealed ? "The reason is sealed with the date" : step.detail,
      step.charge ? `Charge ${money(step.charge)}` : null,
    ]
      .filter(Boolean)
      .join(". ");
    return { id: `${index}`, title, icon, text, meta: formatDateTime(step.at) };
  });
  return (
    <Panel title="History">
      <Timeline items={items} />
    </Panel>
  );
}
