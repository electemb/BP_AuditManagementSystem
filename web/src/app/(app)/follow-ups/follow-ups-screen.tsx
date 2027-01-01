"use client";

import Link from "next/link";
import { useState } from "react";
import { Due, Segments } from "@/components/data";
import { Avatar, Button, Empty, PageHead, Panel, Pill } from "@/components/ui";
import type { ClientOptions, ClientRights, Lead } from "@/lib/client-types";
import { daysUntil } from "@/lib/format";
import { LeadDialogs, schemeName, type LeadDialog } from "../leads/lead-forms";
import { STAGE_TONES } from "../leads/leads-screen";

const GROUPS: [title: string, test: (days: number) => boolean][] = [
  ["Overdue", (days) => days < 0],
  ["Today", (days) => days === 0],
  ["Next 7 days", (days) => days > 0 && days <= 7],
  ["Later", (days) => days > 7],
];

export function FollowUpsScreen({ leads, options, rights }: { leads: Lead[]; options: ClientOptions; rights: ClientRights }) {
  const [whose, setWhose] = useState<"all" | "me">("all");
  const [dialog, setDialog] = useState<LeadDialog | null>(null);
  const due = leads
    .filter((lead) => lead.nextFollowUpOn && (whose === "all" || lead.ownerId === rights.userId))
    .sort((a, b) => a.nextFollowUpOn!.localeCompare(b.nextFollowUpOn!));

  return (
    <>
      <PageHead
        title="Follow-ups"
        description="Calls and meetings promised to leads."
        actions={
          <Segments
            value={whose}
            onChange={setWhose}
            options={[
              ["all", "Everyone"],
              ["me", "Mine"],
            ]}
          />
        }
      />
      <div className="stack">
        {due.length === 0 ? (
          <div className="pn">
            <Empty icon="circle-check" title="No follow-ups waiting" description="A lead appears here when it has a next follow-up date." />
          </div>
        ) : null}
        {GROUPS.map(([title, test]) => {
          const rows = due.filter((lead) => test(daysUntil(lead.nextFollowUpOn!)));
          return rows.length ? (
            <Panel key={title} title={title} raw right={<span className="cnt">{rows.length}</span>}>
              <div className="li">
                {rows.map((lead) => (
                  <div key={lead.id} style={{ flexWrap: "wrap" }}>
                    <Avatar name={lead.contactName ?? lead.businessName} />
                    <Link className="cell" style={{ color: "inherit" }} href={`/leads/${lead.id}`}>
                      <b>{lead.businessName}</b>
                      <small>{[lead.contactName, schemeName(options, lead.schemeCode), lead.ownerName].filter(Boolean).join(", ")}</small>
                    </Link>
                    <Pill tone={STAGE_TONES[lead.stage]}>{lead.stage}</Pill>
                    <Due date={lead.nextFollowUpOn} />
                    {rights.update ? (
                      <div className="row">
                        <Button small onClick={() => setDialog({ kind: "move", lead })}>
                          Move
                        </Button>
                        <Button small kind="n" onClick={() => setDialog({ kind: "activity", lead })}>
                          Log and set next
                        </Button>
                      </div>
                    ) : null}
                  </div>
                ))}
              </div>
            </Panel>
          ) : null;
        })}
      </div>
      <LeadDialogs dialog={dialog} options={options} userId={rights.userId} onClose={() => setDialog(null)} />
    </>
  );
}
