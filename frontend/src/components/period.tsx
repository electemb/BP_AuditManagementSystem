"use client";

import { useState } from "react";
import { Button } from "./ui";

/** Two dates and a button. Either date can be left empty when <c>open</c> is set. */
export function PeriodFilter({ from, to, max, open, onApply }: { from: string; to: string; max?: string; open?: boolean; onApply: (from: string, to: string) => void }) {
  const [first, setFirst] = useState(from);
  const [last, setLast] = useState(to);
  const wrong = first && last && first > last ? "The end is before the start." : !open && (!first || !last) ? "Enter both dates." : null;
  const changed = first !== from || last !== to;
  return (
    <form
      className="row wrap"
      onSubmit={(event) => {
        event.preventDefault();
        if (!wrong) onApply(first, last);
      }}
    >
      <label className="row small">
        <span className="muted">From</span>
        <input type="date" className="in" style={{ width: 160 }} value={first} max={max} onChange={(event) => setFirst(event.target.value)} />
      </label>
      <label className="row small">
        <span className="muted">To</span>
        <input type="date" className="in" style={{ width: 160 }} value={last} max={max} onChange={(event) => setLast(event.target.value)} />
      </label>
      {changed ? (
        <Button type="submit" small disabled={Boolean(wrong)}>
          Show
        </Button>
      ) : null}
      {wrong ? <span className="bad-t small">{wrong}</span> : null}
    </form>
  );
}
