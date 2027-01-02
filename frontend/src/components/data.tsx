"use client";

import { useState, type ReactNode } from "react";
import { daysUntil, formatDate, plural, relativeDay } from "@/lib/format";
import { ConfirmBox, useToast } from "./overlay";
import { Icon } from "./ui";

// Small pieces that show a value the way the design does, used by several screens.

/** Two lines in a table cell or list row: a title and a quieter line under it. */
export function Cell({ title, sub }: { title: string; sub?: string | null }) {
  return (
    <div className="cell">
      <b>{title}</b>
      {sub ? <small>{sub}</small> : null}
    </div>
  );
}

/** A date with how near it is: red once it has passed, amber within a week. Only the date once the matter is done. */
export function Due({ date, none = "Not set", done }: { date: string | null | undefined; none?: string; done?: boolean }) {
  if (!date) return <span className="muted">{none}</span>;
  if (done) return <span className="num nw">{formatDate(date)}</span>;
  const days = daysUntil(date);
  return (
    <div className="cell">
      <span className="num nw">{formatDate(date)}</span>
      <small className={days < 0 ? "bad-t" : days <= 7 ? "warn-t" : ""}>{days < 0 ? `${plural(-days, "day")} overdue` : relativeDay(date)}</small>
    </div>
  );
}

export type RevealResult = { ok: true; value: string } | { ok: false; message: string };

/**
 * Personal data, masked. Those allowed can see it in full after giving a reason, which the
 * API writes to the audit log. The full value is kept only until the page is left.
 */
export function Masked({
  value,
  label,
  canReveal,
  onReveal,
}: {
  value: string | null | undefined;
  /** Completes "Show … in full", for example "the phone number of Priya". */
  label: string;
  canReveal: boolean;
  onReveal: (reason: string) => Promise<RevealResult>;
}) {
  const [full, setFull] = useState<string | null>(null);
  const [asking, setAsking] = useState(false);
  const toast = useToast();

  if (!value) return <span className="muted">Not recorded</span>;
  if (full) return <span className="num">{full}</span>;
  return (
    <span className="row" style={{ display: "inline-flex", gap: 4 }}>
      <span className="num">{value}</span>
      {canReveal ? (
        <button type="button" className="ib sm" aria-label={`Show ${label} in full`} title={`Show ${label} in full`} onClick={() => setAsking(true)}>
          <Icon name="eye" />
        </button>
      ) : null}
      {asking ? (
        <ConfirmBox
          title={`Show ${label} in full`}
          description="Your name, the time and this reason are written to the audit log."
          reasonLabel="Reason for viewing"
          confirmLabel="Show in full"
          onClose={() => setAsking(false)}
          onConfirm={async (reason) => {
            const result = await onReveal(reason);
            if (result.ok) setFull(result.value);
            else toast(result.message, true);
          }}
        />
      ) : null}
    </span>
  );
}

/** A two-way choice in a page heading, such as List and Board. */
export function Segments<T extends string>({ value, options, onChange }: { value: T; options: [value: T, label: string][]; onChange: (value: T) => void }) {
  return (
    <div className="seg" role="group">
      {options.map(([key, label]) => (
        <button key={key} type="button" aria-pressed={key === value} onClick={() => onChange(key)}>
          {label}
        </button>
      ))}
    </div>
  );
}

export function Timeline({ items }: { items: { id: string; title: string; text?: string; meta: string; icon: string }[] }) {
  return (
    <ul className="tl">
      {items.map((item) => (
        <li key={item.id}>
          <i>
            <Icon name={item.icon} />
          </i>
          <b className="strong">{item.title}</b>
          {item.text ? <div className="soft">{item.text}</div> : null}
          <small>{item.meta}</small>
        </li>
      ))}
    </ul>
  );
}

export function Tabs<T extends string>({ value, tabs, onChange }: { value: T; tabs: [key: T, label: string, count?: number][]; onChange: (value: T) => void }) {
  return (
    <div className="tabs" role="tablist">
      {tabs.map(([key, label, count]) => (
        <button key={key} type="button" role="tab" aria-selected={key === value} onClick={() => onChange(key)}>
          {label}
          {count === undefined ? null : <span className="cnt">{count}</span>}
        </button>
      ))}
    </div>
  );
}

export function Muted({ children }: { children: ReactNode }) {
  return <span className="muted">{children}</span>;
}
