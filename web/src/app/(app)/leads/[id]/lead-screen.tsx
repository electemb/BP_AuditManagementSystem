"use client";

import { useState } from "react";
import { Masked, Muted, Timeline } from "@/components/data";
import { Button, DescriptionList, Empty, LinkButton, PageHead, Panel, Pill } from "@/components/ui";
import type { ClientOptions, ClientRights, Lead } from "@/lib/client-types";
import { formatDate, money } from "@/lib/format";
import { revealLead } from "../actions";
import { LeadDialogs, schemeName, type LeadDialog } from "../lead-forms";
import { STAGE_TONES } from "../leads-screen";

const ICONS = { Call: "phone", Meeting: "users", Note: "sticky-note" } as const;

export function LeadScreen({ lead, options, rights }: { lead: Lead; options: ClientOptions; rights: ClientRights }) {
  const [dialog, setDialog] = useState<LeadDialog | null>(null);
  // Anything shown in full is masked again once a dialog closes, so an edit never leaves an old value on screen.
  const [version, setVersion] = useState(0);
  const closeDialog = () => {
    setDialog(null);
    setVersion((current) => current + 1);
  };
  const canChange = rights.update && lead.stage !== "Converted";
  const activities = lead.activities ?? [];

  return (
    <>
      <PageHead
        title={lead.businessName}
        crumbs={[["Leads", "/leads"]]}
        description={
          <>
            {[lead.city, lead.country].filter(Boolean).join(", ")} <Pill tone={STAGE_TONES[lead.stage]}>{lead.stage}</Pill>
          </>
        }
        actions={
          <>
            {canChange ? (
              <>
                <Button icon="pencil" onClick={() => setDialog({ kind: "edit", lead })}>
                  Edit
                </Button>
                <Button icon="phone" onClick={() => setDialog({ kind: "activity", lead })}>
                  Log activity
                </Button>
              </>
            ) : null}
            {rights.enroll && lead.stage !== "Converted" ? (
              <LinkButton kind="p" href={`/enrollments/new?lead=${lead.id}`}>
                Convert to enrollment
              </LinkButton>
            ) : null}
            {rights.remove ? (
              <Button kind="d" icon="trash-2" onClick={() => setDialog({ kind: "delete", lead })}>
                Delete
              </Button>
            ) : null}
          </>
        }
      />
      <div className="cols">
        <div className="c8 stack">
          <Panel title="Activity">
            {activities.length ? (
              <Timeline
                items={activities.map((activity) => ({
                  id: activity.id,
                  title: activity.type,
                  text: activity.summary,
                  meta: [activity.recordedByName, formatDate(activity.occurredOn)].filter(Boolean).join(", "),
                  icon: ICONS[activity.type],
                }))}
              />
            ) : (
              <Empty icon="phone" title="No activity yet" description="Log a call, meeting or note to keep the history together." />
            )}
          </Panel>
        </div>
        <div className="c4 stack">
          <Panel title="Details">
            <DescriptionList
              one
              items={[
                [
                  "Contact",
                  lead.contactName ? (
                    <>
                      {lead.contactName}
                      {lead.jobTitle ? (
                        <>
                          <br />
                          <Muted>{lead.jobTitle}</Muted>
                        </>
                      ) : null}
                    </>
                  ) : null,
                ],
                [
                  "Mobile",
                  <Masked
                    key={`phone-${version}`}
                    value={lead.phone}
                    label={`the phone number of ${lead.contactName ?? lead.businessName}`}
                    canReveal={lead.canUnmask}
                    onReveal={(reason) => revealLead(lead.id, "phone", reason)}
                  />,
                ],
                [
                  "Email",
                  <Masked
                    key={`email-${version}`}
                    value={lead.email}
                    label={`the email of ${lead.contactName ?? lead.businessName}`}
                    canReveal={lead.canUnmask}
                    onReveal={(reason) => revealLead(lead.id, "email", reason)}
                  />,
                ],
                ["Scheme", schemeName(options, lead.schemeCode)],
                ["Workers", lead.workers?.toLocaleString("en-IN")],
                ["Estimated value", lead.estimatedValue === null ? null : money(lead.estimatedValue)],
                ["Source", lead.source],
                ["Owner", lead.ownerName],
                ["Next follow-up", lead.nextFollowUpOn ? formatDate(lead.nextFollowUpOn) : "None"],
                ["Consent", `Recorded, notice ${lead.consentNoticeVersion}`],
                ...(lead.stage === "Lost" ? ([["Lost because", lead.lostReason]] as [string, string | null][]) : []),
                ...(lead.notes ? ([["Notes", lead.notes]] as [string, string][]) : []),
              ]}
            />
          </Panel>
        </div>
      </div>
      <LeadDialogs dialog={dialog} options={options} userId={rights.userId} onClose={closeDialog} afterDelete="/leads" />
    </>
  );
}
