"use client";

import { useState } from "react";
import { ConfirmBox, useToast } from "@/components/overlay";
import { Button, Empty, Icon, PageHead, Panel } from "@/components/ui";
import type { Auditor, AuditorOptions, AvailabilityPeriod } from "@/lib/auditor-types";
import { daysUntil, formatDate, plural } from "@/lib/format";
import type { MyAudit } from "@/lib/scheduling-types";
import { removeDates } from "../auditors/actions";
import { DatesForm } from "../auditors/auditor-dialogs";

type Kind = AvailabilityPeriod["kind"];

const span = (from: string, to: string) => (from === to ? formatDate(from) : `${formatDate(from)} to ${formatDate(to)}`);
const length = (period: AvailabilityPeriod) => plural(daysUntil(period.to) - daysUntil(period.from) + 1, "day");

/**
 * The auditor's own calendar. An external auditor lists the days they can work and is offered
 * audits only on those; a full-time auditor is free on working days unless they add leave.
 */
export function MyDatesScreen({ auditor, options, booked }: { auditor: Auditor; options: AuditorOptions; booked: MyAudit[] }) {
  const toast = useToast();
  const external = auditor.type === "External";
  const [adding, setAdding] = useState<Kind | null>(null);
  const [removing, setRemoving] = useState<AvailabilityPeriod | null>(null);
  const of = (kind: Kind) => auditor.availability.filter((period) => period.kind === kind).sort((a, b) => a.from.localeCompare(b.from));

  const list = (kind: Kind, none: string) => {
    const periods = of(kind);
    return periods.length ? (
      <div className="li">
        {periods.map((period) => (
          <div key={period.id}>
            <Icon name={kind === "Available" ? "calendar-check" : "calendar-off"} />
            <span className="cell sp">
              <b>{span(period.from, period.to)}</b>
              <small>{period.label || length(period)}</small>
            </span>
            <button type="button" className="ib" aria-label={`Remove ${span(period.from, period.to)}`} title="Remove these dates" onClick={() => setRemoving(period)}>
              <Icon name="trash-2" />
            </button>
          </div>
        ))}
      </div>
    ) : (
      <Empty icon="calendar-days" title="Nothing added" description={none} />
    );
  };

  return (
    <>
      <PageHead
        title="My dates"
        description={external ? "Operations can offer you audits only on dates you list as available." : "You are available on working days unless you add leave."}
        crumbs={[["Booked", "/booked"]]}
        actions={
          <Button kind="p" icon="plus" onClick={() => setAdding(external ? "Available" : "Leave")}>
            {external ? "Add available dates" : "Add leave"}
          </Button>
        }
      />
      <div className="cols">
        {external ? (
          <div className="c6">
            <Panel title="Available" raw>
              {list("Available", "Add the dates you can work.")}
            </Panel>
          </div>
        ) : null}
        <div className="c6">
          <Panel
            title={external ? "Not available" : "Leave"}
            raw
            right={
              external ? (
                <Button small onClick={() => setAdding("Leave")}>
                  Add
                </Button>
              ) : null
            }
          >
            {list("Leave", "Add days you cannot work.")}
          </Panel>
        </div>
        <div className="c6">
          <Panel title="Booked audits" raw>
            {booked.length ? (
              <div className="li">
                {booked.map((audit) => (
                  <div key={audit.auditId}>
                    <Icon name="clipboard-list" />
                    <span className="cell">
                      <b>{span(audit.firstDay, audit.lastDay)}</b>
                      <small>
                        {audit.facilityName}, {plural(audit.manDays, "day")}
                      </small>
                    </span>
                  </div>
                ))}
              </div>
            ) : (
              <Empty icon="clipboard-list" title="No audits booked" description="Accepted audits appear here." />
            )}
          </Panel>
        </div>
      </div>

      {adding ? (
        <DatesForm
          auditor={auditor}
          kind={adding}
          options={options}
          mine
          onClose={() => setAdding(null)}
          onSaved={() => {
            setAdding(null);
            toast("Dates added");
          }}
        />
      ) : null}
      {removing ? (
        <ConfirmBox
          title="Remove these dates?"
          description={removing.kind === "Available" ? "You will not be offered audits on them." : "You may be offered audits on them."}
          confirmLabel="Remove dates"
          danger
          onClose={() => setRemoving(null)}
          onConfirm={async () => {
            const result = await removeDates(auditor.id, removing.id);
            toast(result.ok ? result.message : result.error, !result.ok);
          }}
        />
      ) : null}
    </>
  );
}
