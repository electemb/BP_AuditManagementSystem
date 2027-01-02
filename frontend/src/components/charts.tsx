"use client";

import { useState, type ReactNode } from "react";
import { Icon, Panel } from "./ui";

// Charts in the approved design: bars in rows, a ring, and bars in columns. Colours are --c1 to --c5 and
// belong to what they stand for, so a filter never repaints them. Every figure is also written out as text.

type Tip = { text: string; x: number; y: number } | null;

/** Shows the data-tip text of whatever is under the pointer, or has the focus, inside it. */
function Tips({ children }: { children: ReactNode }) {
  const [tip, setTip] = useState<Tip>(null);
  const textOf = (target: EventTarget) => (target as Element).closest?.("[data-tip]")?.getAttribute("data-tip") ?? null;
  return (
    <div
      onPointerMove={(event) => {
        const text = textOf(event.target);
        setTip(text ? { text, x: event.clientX, y: event.clientY } : null);
      }}
      onPointerLeave={() => setTip(null)}
      onFocus={(event) => {
        const text = textOf(event.target);
        const box = event.target.getBoundingClientRect();
        setTip(text ? { text, x: box.left + box.width / 2, y: box.top } : null);
      }}
      onBlur={() => setTip(null)}
    >
      {children}
      {tip ? (
        <div id="tip" role="status" style={{ left: Math.max(8, Math.min(tip.x + 12, window.innerWidth - 272)), top: Math.max(8, tip.y - 44) }}>
          {tip.text}
        </div>
      ) : null}
    </div>
  );
}

const colour = (index: number) => `var(--c${index})`;

export function Legend({ items }: { items: [label: string, colour: number][] }) {
  return (
    <div className="lg">
      {items.map(([label, index]) => (
        <span key={label}>
          <i style={{ background: colour(index) }} />
          {label}
        </span>
      ))}
    </div>
  );
}

export type Bar = { id?: string; label: string; value: number; colour?: number; note?: string };

export function RowBars({ bars, format = String, empty = "Nothing to show." }: { bars: Bar[]; format?: (value: number) => string; empty?: string }) {
  if (!bars.length) return <p className="muted">{empty}</p>;
  const most = Math.max(1, ...bars.map((bar) => bar.value));
  return (
    <Tips>
      <div className="hb">
        {bars.map((bar) => (
          <div key={bar.id ?? bar.label} data-tip={`${bar.label}: ${format(bar.value)}${bar.note ? `\n${bar.note}` : ""}`}>
            <span className="trunc">{bar.label}</span>
            <div className="bar">{bar.value > 0 ? <i style={{ width: `${(bar.value / most) * 100}%`, background: colour(bar.colour ?? 1) }} /> : null}</div>
            <b className="num strong">{format(bar.value)}</b>
          </div>
        ))}
      </div>
    </Tips>
  );
}

const RADIUS = 15.915; // A ring of this radius is 100 long, so a length is a percentage.

export function Ring({ parts, unit }: { parts: Bar[]; unit: string }) {
  const total = parts.reduce((sum, part) => sum + part.value, 0);
  const share = (part: Bar) => (total ? (part.value / total) * 100 : 0);
  return (
    <Tips>
      <div className="dn-w">
        <svg viewBox="0 0 42 42" role="img" aria-label={parts.map((part) => `${part.label} ${part.value}`).join(", ")}>
          {total ? null : <circle cx="21" cy="21" r={RADIUS} fill="none" stroke="var(--line)" strokeWidth="5" />}
          {parts.map((part, index) => {
            const before = parts.slice(0, index).reduce((sum, other) => sum + share(other), 0);
            const length = share(part);
            if (!length) return null;
            const drawn = length === 100 ? 100 : Math.max(0.4, length - 0.8);
            return (
              <circle
                key={part.label}
                cx="21"
                cy="21"
                r={RADIUS}
                fill="none"
                stroke={colour(part.colour ?? index + 1)}
                strokeWidth="5"
                strokeDasharray={`${drawn} ${100 - drawn}`}
                strokeDashoffset={25 - before}
                data-tip={`${part.label}: ${part.value} (${Math.round(length)}%)`}
              />
            );
          })}
          <text x="21" y="21.5" textAnchor="middle" style={{ font: "600 7px var(--sans)", fill: "var(--ink)" }}>
            {total}
          </text>
          <text x="21" y="26" textAnchor="middle" style={{ font: "3px var(--sans)", fill: "var(--ink-3)" }}>
            {unit}
          </text>
        </svg>
        <ul>
          {parts.map((part, index) => (
            <li key={part.label}>
              <i style={{ background: colour(part.colour ?? index + 1) }} />
              {part.label}
              <b className="num">{part.value}</b>
            </li>
          ))}
        </ul>
      </div>
    </Tips>
  );
}

export type Series = { name: string; colour: number; values: number[] };

const HEIGHT = 200;

/** A round number at or above the value that can be cut in four whole parts, so an axis never counts in halves. */
function roundUp(value: number): number {
  if (value <= 4) return 4;
  const power = 10 ** Math.floor(Math.log10(value));
  return [1.2, 1.6, 2, 2.4, 3.2, 4, 6, 8, 12].map((step) => Math.round(step * power)).find((top) => top >= value && top % 4 === 0) ?? value;
}

/** Bars in columns, next to each other or stacked, in a panel that can also show the figures as a table. */
export function ColumnPanel({
  title,
  description,
  columns,
  series,
  stacked,
  format = String,
  short = format,
  className,
}: {
  title: string;
  description?: string;
  columns: string[];
  series: Series[];
  stacked?: boolean;
  format?: (value: number) => string;
  /** For the axis, where there is little room. */
  short?: (value: number) => string;
  className?: string;
}) {
  const [table, setTable] = useState(false);
  const sumAt = (index: number) => series.reduce((sum, item) => sum + item.values[index], 0);
  const top = roundUp(Math.max(0, ...columns.map((_, index) => (stacked ? sumAt(index) : Math.max(0, ...series.map((item) => item.values[index]))))));
  const label = table ? "Show chart" : "Show as table";
  return (
    <Panel
      title={title}
      description={description}
      className={className}
      right={
        <button type="button" className="ib sm" aria-label={label} title={label} onClick={() => setTable(!table)}>
          <Icon name={table ? "chart-column" : "table"} />
        </button>
      }
    >
      {table ? (
        <div className="mx">
          <table>
            <thead>
              <tr>
                <th />
                {series.map((item) => (
                  <th key={item.name} style={{ textAlign: "right" }}>
                    {item.name}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {columns.map((column, index) => (
                <tr key={column}>
                  <th scope="row">{column}</th>
                  {series.map((item) => (
                    <td key={item.name} className="num" style={{ textAlign: "right" }}>
                      {format(item.values[index])}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : columns.length === 0 ? (
        <p className="muted">Nothing to show.</p>
      ) : (
        <Tips>
          {series.length > 1 ? (
            <div style={{ marginBottom: 18 }}>
              <Legend items={series.map((item) => [item.name, item.colour])} />
            </div>
          ) : null}
          <div style={{ display: "grid", gridTemplateColumns: "auto 1fr", columnGap: 10 }}>
            <div aria-hidden="true" className="muted num small" style={{ position: "relative", height: HEIGHT, minWidth: 30 }}>
              <span style={{ visibility: "hidden" }}>{short(top)}</span>
              {[0, 1, 2, 3, 4].map((step) => (
                <span key={step} style={{ position: "absolute", right: 0, bottom: (HEIGHT * step) / 4 - 9 }}>
                  {short((top * step) / 4)}
                </span>
              ))}
            </div>
            <div style={{ position: "relative", height: HEIGHT, borderBottom: "1px solid var(--line-2)" }}>
              {[1, 2, 3, 4].map((step) => (
                <div key={step} style={{ position: "absolute", left: 0, right: 0, bottom: (HEIGHT * step) / 4, borderTop: "1px solid var(--line)" }} />
              ))}
              <div style={{ position: "absolute", inset: 0, display: "flex" }}>
                {columns.map((column, index) => {
                  const filled = series.filter((item) => item.values[index] > 0);
                  return (
                    <div
                      key={column}
                      role="img"
                      tabIndex={0}
                      aria-label={`${column}: ${series.map((item) => `${item.name} ${format(item.values[index])}`).join(", ")}`}
                      data-tip={[column, ...series.map((item) => `${item.name}: ${format(item.values[index])}`), ...(stacked && series.length > 1 ? [`Total: ${format(sumAt(index))}`] : [])].join("\n")}
                      style={{ flex: 1, minWidth: 0, display: "flex", flexDirection: stacked ? "column-reverse" : "row", alignItems: stacked ? "center" : "flex-end", justifyContent: stacked ? "flex-start" : "center", gap: 2 }}
                    >
                      {(stacked ? filled : series).map((item) => (
                        <i
                          key={item.name}
                          style={{
                            display: "block",
                            flex: "none",
                            width: stacked ? "min(44px, 60%)" : `min(28px, ${70 / series.length}%)`,
                            height: Math.max(item.values[index] > 0 ? 2 : 0, (item.values[index] / top) * HEIGHT - (stacked ? 2 : 0)),
                            background: colour(item.colour),
                            borderRadius: !stacked || item === filled[filled.length - 1] ? "4px 4px 0 0" : 0,
                          }}
                        />
                      ))}
                    </div>
                  );
                })}
              </div>
            </div>
            <span />
            <div aria-hidden="true" className="small soft" style={{ display: "flex", paddingTop: 6 }}>
              {columns.map((column) => (
                <span key={column} className="trunc" style={{ flex: 1, textAlign: "center", minWidth: 0, padding: "0 2px" }}>
                  {column}
                </span>
              ))}
            </div>
          </div>
        </Tips>
      )}
    </Panel>
  );
}
