"use client";

import { useState } from "react";
import { useToast } from "@/components/overlay";
import { Button, DescriptionList, Icon, Note, PageHead, Panel, Pill } from "@/components/ui";
import { formatDate, plural, relativeDay } from "@/lib/format";
import type { AuditFindings, AuditPortal, AuditReview, AuditVisit, ExpenseAuditOption } from "@/lib/scheduling-types";
import { COMMUNICATION_LABELS } from "../../allocation/allocation-model";
import { useFindings } from "../../findings/finding-parts";
import { PortalLink, PortalPanels, usePortal } from "../../portal/portal-parts";
import { ReviewPanels, useReview } from "../../reviews/review-parts";
import { AUDIT_STATUS_LABELS, metres, timeOf } from "../visit-model";
import { VisitPanels } from "../visit-panels";
import { CheckDialog, ExpenseForm, useOfficeDialogs } from "../visit-parts";

type OwnDialog = "in" | "out" | "expense";

function dateText(audit: AuditVisit): React.ReactNode {
  const { date } = audit;
  if (!date.set) return "Not set";
  if (date.sealed) {
    return date.windowFrom ? `Between ${formatDate(date.windowFrom)} and ${formatDate(date.windowTo)}. The exact day is sealed.` : "Sealed until the auditor arrives";
  }
  return date.firstDay === date.lastDay ? formatDate(date.firstDay) : `${formatDate(date.firstDay)} to ${formatDate(date.lastDay)}`;
}

/** One audit with its visit: where and when the auditor arrived and left, and what they claimed. */
export function AuditVisitScreen({
  audit,
  portal,
  findings,
  review,
  claimAudits,
}: {
  audit: AuditVisit;
  portal: AuditPortal | null;
  /** Null until the report is released. */
  findings: AuditFindings | null;
  review: AuditReview | null;
  claimAudits: ExpenseAuditOption[];
}) {
  const toast = useToast();
  const office = useOfficeDialogs();
  const tracking = usePortal(portal);
  const following = useFindings(findings);
  const reviewing = useReview(review);
  const [own, setOwn] = useState<OwnDialog | null>(null);
  const { visit, can } = audit;
  const secret = audit.communication === "SemiAnnounced" || audit.communication === "Unannounced";
  const pinned = audit.latitude !== null && audit.longitude !== null;
  const close = () => setOwn(null);
  const saved = (message: string) => {
    close();
    toast(message);
  };

  const directions = pinned ? (
    <a className="b" target="_blank" rel="noopener noreferrer" href={`https://www.google.com/maps?q=${audit.latitude},${audit.longitude}`}>
      <Icon name="navigation" />
      Directions
    </a>
  ) : null;

  // The auditor's next step, as one large block that is easy to hit on a phone.
  const next = !can.mine ? null : can.checkIn ? (
    <div className="bigact">
      <div>
        <h2>You are due on site</h2>
        <p>Check in when you reach {audit.facilityName}. Your time and location are recorded.</p>
      </div>
      <Button kind="p" icon="map-pin" onClick={() => setOwn("in")}>
        Check in
      </Button>
    </div>
  ) : audit.status === "Scheduled" && audit.date.firstDay ? (
    <div className="bigact">
      <div>
        <h2>Audit starts {relativeDay(audit.date.firstDay).toLowerCase()}</h2>
        <p>
          {formatDate(audit.date.firstDay)}, {plural(audit.manDays, "man-day")}.{secret ? " This date is secret. Do not contact the site." : ""}
        </p>
      </div>
      {directions}
    </div>
  ) : can.checkOut && visit ? (
    <div className="bigact">
      <div>
        <h2>You are on site</h2>
        <p>
          Checked in at {timeOf(visit.checkInAt)} on {formatDate(visit.checkInAt)}.
        </p>
      </div>
      <Button kind="p" icon="log-out" onClick={() => setOwn("out")}>
        Check out
      </Button>
      <Button onClick={() => setOwn("expense")}>Add expense</Button>
    </div>
  ) : null;

  return (
    <>
      <PageHead
        title={audit.facilityName}
        description={
          <>
            {audit.number}, {audit.companyName} <Pill>{AUDIT_STATUS_LABELS[audit.status]}</Pill>
            {visit?.outside ? (
              <>
                {" "}
                <Pill tone="bad">{`Check-in outside ${metres(audit.radiusMetres)}`}</Pill>
              </>
            ) : null}
          </>
        }
        crumbs={[can.mine ? ["Booked", "/booked"] : ["Visits and expenses", "/visits"]]}
        actions={
          <>
            {can.confirm ? (
              <Button kind="p" icon="check" onClick={() => office.manual(audit.auditId, audit.facilityName, audit.today)}>
                Confirm visit manually
              </Button>
            ) : null}
            {can.confirmFieldwork ? <Button onClick={() => office.fieldwork(audit.auditId)}>Confirm fieldwork done</Button> : null}
            {can.addExpense && !can.checkOut ? (
              <Button icon="plus" onClick={() => setOwn("expense")}>
                Add expense
              </Button>
            ) : null}
            {tracking.actions}
            {following.actions}
            {reviewing.actions}
          </>
        }
      />
      <div className="stack">
        {next}
        {audit.status === "Returned" && review?.review ? (
          <Note kind="warn" icon="rotate-ccw">
            <p>
              Returned by {review.review.reviewerName}: {review.review.comments}
            </p>
            <p>Correct the record on {review.portal.portalName}, then send it again.</p>
          </Note>
        ) : null}
        <Panel title="Audit">
          <DescriptionList
            items={[
              ["Scheme", audit.schemeName],
              ["Date", dateText(audit)],
              ["Type", audit.communication ? <Pill key="type">{COMMUNICATION_LABELS[audit.communication]}</Pill> : "Not set"],
              ["Man-days", audit.manDays],
              ["Auditor", audit.auditorName ?? "Not chosen"],
              ["Venue", audit.address ?? "Not on file"],
              ...(portal?.reference ? ([["Portal reference", <PortalLink key="p" portal={portal} />]] as [string, React.ReactNode][]) : []),
            ]}
          />
        </Panel>

        {following.panel}
        {portal?.reference ? <PortalPanels audit={portal} model={tracking} /> : null}
        {review?.review ? <ReviewPanels audit={review} model={reviewing} /> : null}
        <VisitPanels audit={audit} office={office} />
      </div>

      {office.element}
      {tracking.element}
      {following.element}
      {reviewing.element}
      {own === "in" || own === "out" ? <CheckDialog site={audit} out={own === "out"} radius={audit.radiusMetres} onClose={close} onSaved={saved} /> : null}
      {own === "expense" ? <ExpenseForm audits={claimAudits} auditId={audit.auditId} today={audit.today} onClose={close} onSaved={saved} /> : null}
    </>
  );
}
