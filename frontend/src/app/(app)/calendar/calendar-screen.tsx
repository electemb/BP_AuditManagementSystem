"use client";

import Link from "next/link";
import { useState, type ReactNode } from "react";
import { AuditDate } from "@/components/audit-date";
import { Segments } from "@/components/data";
import { Button, Empty, Icon, PageHead, Panel } from "@/components/ui";
import { addDays, formatDate } from "@/lib/format";
import type { AuditCalendar, AuditListItem, CalendarAuditor } from "@/lib/scheduling-types";
import { COMMUNICATION_LABELS } from "../allocation/allocation-model";

type View = "month" | "auditors";

const SPAN = 28;
const WEEK = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];
const LEGEND = [
  ["Announced", "var(--tint)"],
  ["Semi-announced", "var(--info-bg)"],
  ["Unannounced", "var(--warn-bg)"],
  ["Leave", "var(--vio-bg)"],
];

const monthName = new Intl.DateTimeFormat("en-GB", { month: "long", year: "numeric", timeZone: "UTC" });
const weekday = (iso: string) => new Date(iso).getUTCDay();
const dayOfMonth = (iso: string) => Number(iso.slice(8));
const eventClass = (audit: AuditListItem) => `ev ${audit.communication === "SemiAnnounced" ? "semi" : audit.communication === "Unannounced" ? "un" : ""}`;
const covers = (from: string | null, to: string | null, day: string) => from !== null && to !== null && from <= day && to >= day;

/** The first day of the month this many months from today. */
function monthStart(today: string, offset: number): string {
  return new Date(Date.UTC(Number(today.slice(0, 4)), Number(today.slice(5, 7)) - 1 + offset, 1)).toISOString().slice(0, 10);
}

/** Audit days and leave, by month or by auditor. A sealed date is never placed on a day. */
export function CalendarScreen({ calendar, linkAuditors }: { calendar: AuditCalendar; linkAuditors: boolean }) {
  const [view, setView] = useState<View>("month");
  const [offset, setOffset] = useState(0);
  const open = calendar.audits.filter((audit) => !audit.date.sealed);
  const hidden = calendar.audits.filter((audit) => audit.date.sealed);
  const first = monthStart(calendar.today, offset);
  const from = addDays(calendar.today, offset * SPAN - 2);

  return (
    <>
      <PageHead
        title="Calendar"
        description="Audit days and leave."
        actions={
          <Segments
            value={view}
            options={[
              ["month", "Month"],
              ["auditors", "Auditors"],
            ]}
            onChange={(next) => {
              setView(next);
              setOffset(0);
            }}
          />
        }
      />
      <div className="stack">
        <section className="pn">
          <header>
            <h2>{view === "month" ? monthName.format(new Date(first)) : `${formatDate(from)} to ${formatDate(addDays(from, SPAN - 1))}`}</h2>
            <div className="row">
              <button type="button" className="ib sm" aria-label="Earlier" title="Earlier" onClick={() => setOffset(offset - 1)}>
                <Icon name="chevron-left" />
              </button>
              <Button small onClick={() => setOffset(0)}>
                Today
              </Button>
              <button type="button" className="ib sm" aria-label="Later" title="Later" onClick={() => setOffset(offset + 1)}>
                <Icon name="chevron-right" />
              </button>
            </div>
          </header>
          <div className="lg" style={{ padding: "12px 16px" }}>
            {LEGEND.map(([label, colour]) => (
              <span key={label}>
                <i style={{ background: colour, border: "1px solid var(--line-2)" }} />
                {label}
              </span>
            ))}
          </div>
          {view === "month" ? (
            <Month first={first} today={calendar.today} audits={open} />
          ) : (
            <Auditors from={from} today={calendar.today} audits={open} auditors={calendar.auditors} link={linkAuditors} />
          )}
        </section>
        {hidden.length ? (
          <Panel title="Dates sealed for your role" description="These audits are planned but not on the calendar above." raw>
            <div className="li">
              {hidden.map((audit) => (
                <Link key={audit.auditId} href={`/audits/${audit.auditId}`}>
                  <span className="cell">
                    <b>{audit.companyName}</b>
                    <small>
                      {audit.schemeName}
                      {audit.communication ? `, ${COMMUNICATION_LABELS[audit.communication].toLowerCase()}` : ""}
                    </small>
                  </span>
                  <AuditDate date={audit.date} communication={audit.communication} status={audit.status} />
                </Link>
              ))}
            </div>
          </Panel>
        ) : null}
      </div>
    </>
  );
}

function Month({ first, today, audits }: { first: string; today: string; audits: AuditListItem[] }) {
  const start = addDays(first, -((weekday(first) + 6) % 7));
  return (
    <div className="mc">
      {WEEK.map((name) => (
        <div key={name} className="h">
          {name}
        </div>
      ))}
      {Array.from({ length: 42 }, (_, index) => addDays(start, index)).map((day) => (
        <div key={day} className={`c ${day.slice(0, 7) === first.slice(0, 7) ? "" : "o"} ${day === today ? "t" : ""}`}>
          <b>{dayOfMonth(day)}</b>
          {audits
            .filter((audit) => covers(audit.date.firstDay, audit.date.lastDay, day))
            .map((audit) => (
              <Link
                key={audit.auditId}
                href={`/audits/${audit.auditId}`}
                className={eventClass(audit)}
                title={`${audit.facilityName}\n${audit.schemeName}\n${audit.auditorName ?? "No auditor yet"}`}
              >
                {audit.companyName}
              </Link>
            ))}
        </div>
      ))}
    </div>
  );
}

function Auditors({ from, today, audits, auditors, link }: { from: string; today: string; audits: AuditListItem[]; auditors: CalendarAuditor[]; link: boolean }) {
  const days = Array.from({ length: SPAN }, (_, index) => addDays(from, index));
  const shade = (day: string) => (day === today ? "now" : weekday(day) === 0 ? "we" : "");
  if (!auditors.length) {
    return <Empty icon="users" title="No active auditors" description="Auditors appear here once their onboarding is complete." />;
  }

  /** One row: each audit, leave or busy period is one cell across its days. */
  function cells(auditor: CalendarAuditor): ReactNode[] {
    const own = audits.filter((audit) => audit.auditorId === auditor.auditorId);
    const row: ReactNode[] = [];
    for (let index = 0; index < SPAN; ) {
      const day = days[index];
      const audit = own.find((candidate) => covers(candidate.date.firstDay, candidate.date.lastDay, day));
      const leave = audit ? undefined : auditor.leave.find((period) => covers(period.from, period.to, day));
      const busy = audit || leave ? undefined : auditor.busy.find((period) => covers(period.from, period.to, day));
      const end = audit?.date.lastDay ?? leave?.to ?? busy?.to ?? day;
      let length = 1;
      // A busy range is long and uncertain, so it gives way to anything that is known.
      const blocked = (next: string) =>
        busy !== undefined && (own.some((other) => covers(other.date.firstDay, other.date.lastDay, next)) || auditor.leave.some((period) => covers(period.from, period.to, next)));
      while (index + length < SPAN && days[index + length] <= end && !blocked(days[index + length])) length++;
      row.push(
        <td key={day} colSpan={length} className={shade(day)}>
          {audit ? (
            <Link href={`/audits/${audit.auditId}`} className={eventClass(audit)} title={`${audit.facilityName}\n${audit.schemeName}`}>
              {length > 1 ? audit.companyName : audit.companyName.slice(0, 4)}
            </Link>
          ) : leave ? (
            <span className="ev lv" title="Leave">
              {length > 1 ? "Leave" : "L"}
            </span>
          ) : busy ? (
            <span className="ev busy" title="An audit on some of these days. The exact date is sealed for your role.">
              {length > 1 ? "Busy in this range" : "B"}
            </span>
          ) : null}
        </td>,
      );
      index += length;
    }
    return row;
  }

  return (
    <div className="gantt" tabIndex={0} role="region" aria-label="Auditor timeline">
      <table>
        <thead>
          <tr>
            <th>Auditor</th>
            {days.map((day) => (
              <th key={day} className={shade(day)}>
                {"SMTWTFS"[weekday(day)]}
                <br />
                <b className="num">{dayOfMonth(day)}</b>
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {auditors.map((auditor) => (
            <tr key={auditor.auditorId}>
              <td>
                {link ? (
                  <Link href={`/auditors/${auditor.auditorId}`} style={{ color: "inherit" }}>
                    <b className="strong">{auditor.name}</b>
                  </Link>
                ) : (
                  <b className="strong">{auditor.name}</b>
                )}
                <br />
                <span className="muted">{auditor.employment}</span>
              </td>
              {cells(auditor)}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
