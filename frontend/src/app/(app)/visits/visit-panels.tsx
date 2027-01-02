"use client";

import { Button, DescriptionList, Empty, Note, Panel, Pill } from "@/components/ui";
import { formatDate, formatDateTime, money, plural } from "@/lib/format";
import type { AuditVisit } from "@/lib/scheduling-types";
import { metres, sumOf } from "./visit-model";
import { ExpenseRow, VisitMap, type useOfficeDialogs } from "./visit-parts";

/** Where and when the auditor arrived and left, and what they claimed. On the auditor's page and on the audit itself. */
export function VisitPanels({ audit, office }: { audit: AuditVisit; office: ReturnType<typeof useOfficeDialogs> }) {
  const { visit, can, expenses } = audit;
  return (
    <>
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
    </>
  );
}
