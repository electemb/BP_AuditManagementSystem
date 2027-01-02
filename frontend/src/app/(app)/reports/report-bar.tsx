"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { Tabs } from "@/components/data";
import { PickList } from "@/components/overlay";
import { PeriodFilter } from "@/components/period";
import { Button, Icon } from "@/components/ui";
import type { ReportFilter, ReportTab } from "./report-model";

function addressOf(tab: ReportTab, { schemes, from, to }: ReportFilter): string {
  const query = new URLSearchParams({ tab });
  for (const scheme of schemes) query.append("scheme", scheme);
  if (from) query.set("from", from);
  if (to) query.set("to", to);
  return `/reports?${query}`;
}

/** Which report, for which schemes and dates. The choice is in the address, so a report can be shared or bookmarked. */
export function ReportBar({ tab, tabs, schemes, filter }: { tab: ReportTab; tabs: [ReportTab, string][]; schemes: string[]; filter: ReportFilter }) {
  const router = useRouter();
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);
  const [picked, setPicked] = useState(filter.schemes);
  const go = (changes: Partial<ReportFilter>, to: ReportTab = tab) => router.push(addressOf(to, { ...filter, ...changes }), { scroll: false });
  const filtered = filter.schemes.length > 0 || filter.from || filter.to;
  return (
    <>
      <Tabs value={tab} tabs={tabs} onChange={(next) => go({}, next)} />
      {tab === "compliance" ? null : (
        <div className="row wrap" style={{ marginBottom: 16 }}>
          <button
            type="button"
            className={`fb ${filter.schemes.length ? "on" : ""}`}
            aria-haspopup="listbox"
            aria-expanded={Boolean(anchor)}
            onClick={(event) => {
              setPicked(filter.schemes);
              setAnchor(event.currentTarget);
            }}
          >
            <span className="trunc">{filter.schemes.length ? `Scheme: ${filter.schemes.join(", ")}` : "All schemes"}</span>
            <Icon name="chevron-down" />
          </button>
          <PeriodFilter key={`${filter.from}|${filter.to}`} open from={filter.from} to={filter.to} onApply={(from, to) => go({ from, to })} />
          {filtered ? (
            <Button kind="g" onClick={() => go({ schemes: [], from: "", to: "" })}>
              Clear
            </Button>
          ) : null}
        </div>
      )}
      {anchor ? (
        <PickList
          anchor={anchor}
          multi
          options={schemes.map((scheme) => ({ value: scheme, label: scheme }))}
          value={picked}
          onPick={setPicked}
          onClose={() => {
            setAnchor(null);
            if (picked.join("|") !== filter.schemes.join("|")) go({ schemes: picked });
          }}
        />
      ) : null}
    </>
  );
}
