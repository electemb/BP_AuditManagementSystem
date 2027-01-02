"use client";

import { useState } from "react";
import { useToast } from "@/components/overlay";
import { Button, DescriptionList, Empty, Icon, Note, PageHead, Panel, Pill } from "@/components/ui";
import { formatDate, formatDateTime, money, plural, relativeDay } from "@/lib/format";
import type { AuditVisit, ExpenseAuditOption } from "@/lib/scheduling-types";
import { COMMUNICATION_LABELS } from "../../allocation/allocation-model";
import { AUDIT_STATUS_LABELS, metres, sumOf, timeOf } from "../visit-model";
import { CheckDialog, ExpenseForm, ExpenseRow, VisitMap, useOfficeDialogs } from "../visit-parts";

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
export function AuditVisitScreen({ audit, claimAudits }: { audit: AuditVisit; claimAudits: ExpenseAuditOption[] }) {
  const toast = useToast();
  const office = useOfficeDialogs();
  const [own, setOwn] = useState<OwnDialog | null>(null);
  const { visit, can, expenses } = audit;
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
          </>
        }
      />
      <div className="stack">
        {next}
        <Panel title="Audit">
          <DescriptionList
            items={[
              ["Scheme", audit.schemeName],
              ["Date", dateText(audit)],
              ["Type", audit.communication ? <Pill key="type">{COMMUNICATION_LABELS[audit.communication]}</Pill> : "Not set"],
              ["Man-days", audit.manDays],
              ["Auditor", audit.auditorName ?? "Not chosen"],
              ["Venue", audit.address ?? "Not on file"],
            ]}
          />
        </Panel>

        {visit ? (
          <>
            <Panel
              title="Location check"
              right={
                visit.manual ? (
                  <Pill tone="warn">Manual</Pill>
                ) : visit.distanceMetres === null ? (
                  <Pill>No facility pin</Pill>
                ) : (
                  <Pill tone={visit.outside ? "bad" : "ok"}>{`${visit.outside ? "Outside" : "Within"} ${metres(audit.radiusMetres)}`}</Pill>
                )
              }
            >
              {visit.manual ? (
                <Note kind="warn">
                  Confirmed by {visit.recordedBy}. {visit.manualReason}
                </Note>
              ) : visit.distanceMetres === null ? (
                <Note>The facility has no pin on the map, so the distance could not be measured. The phone&apos;s location is kept with the visit.</Note>
              ) : (
                <div className="row wrap" style={{ gap: 24, alignItems: "center" }}>
                  <VisitMap distance={visit.distanceMetres} radius={audit.radiusMetres} />
                  <p className="soft" style={{ flex: 1, minWidth: 200 }}>
                    {visit.outside
                      ? `The check-in was ${metres(visit.distanceMetres)} from the facility pin, further than the ${metres(audit.radiusMetres)} allowed. It was kept and flagged.`
                      : `The check-in was ${metres(visit.distanceMetres)} from the facility pin.`}
                  </p>
                </div>
              )}
            </Panel>
            <Panel title="Attendance">
              <DescriptionList
                items={[
                  ["Check-in", formatDateTime(visit.checkInAt)],
                  ["Check-out", visit.checkOutAt ? formatDateTime(visit.checkOutAt) : "Still on site"],
                  ["Recorded by", visit.recordedBy],
                  ["Method", visit.manual ? "Manual" : "Phone, with GPS"],
                  ...(visit.checkOutReason
                    ? ([["Fieldwork confirmed by", `${visit.checkOutBy ?? "Operations"}. ${visit.checkOutReason}`]] as [string, React.ReactNode][])
                    : []),
                ]}
              />
            </Panel>
          </>
        ) : (
          <div className="pn">
            <Empty icon="map-pin" title="No check-in yet" description="The auditor checks in from a phone on arrival. Operations can confirm the visit if there is no signal.">
              {can.confirm ? (
                <Button kind="p" onClick={() => office.manual(audit.auditId, audit.facilityName, audit.today)}>
                  Confirm visit manually
                </Button>
              ) : null}
            </Empty>
          </div>
        )}

        {expenses ? (
          <Panel title="Expenses" description={expenses.length ? `${plural(expenses.length, "claim")}, ${money(sumOf(expenses.filter((e) => e.status !== "Rejected")))} not rejected` : undefined} raw>
            {expenses.length ? (
              <div className="li">
                {expenses.map((expense) => (
                  <ExpenseRow key={expense.id} expense={expense} sub={formatDate(expense.spentOn)} onApprove={can.approve ? () => void office.approve(expense) : undefined} />
                ))}
              </div>
            ) : (
              <Empty icon="receipt" title="No expenses yet" description="Claims for this audit appear here." />
            )}
          </Panel>
        ) : null}
      </div>

      {office.element}
      {own === "in" || own === "out" ? <CheckDialog site={audit} out={own === "out"} radius={audit.radiusMetres} onClose={close} onSaved={saved} /> : null}
      {own === "expense" ? <ExpenseForm audits={claimAudits} auditId={audit.auditId} today={audit.today} onClose={close} onSaved={saved} /> : null}
    </>
  );
}
