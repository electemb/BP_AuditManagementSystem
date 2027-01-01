"use client";

import Link from "next/link";
import { useState } from "react";
import { Tabs } from "@/components/data";
import { useToast } from "@/components/overlay";
import { Avatar, Button, DescriptionList, Empty, Icon, Note, PageHead, Panel, Pill } from "@/components/ui";
import { formatDate, money } from "@/lib/format";
import type { AllocationDetail, AllocationList, AllocationListItem, Candidate, OfferLine } from "@/lib/scheduling-types";
import { DatesForm, RulesBox, SendOfferForm, useOfferDialogs } from "./allocation-dialogs";
import { COMMUNICATION_LABELS, rangeText, shortDay } from "./allocation-model";

const HEAD = ["Allocation", "Set the dates, then offer the audit to an eligible auditor."] as const;
const WAITING = "Another offer is waiting for a reply";

type Dialog = { kind: "dates" } | { kind: "offer" | "rules"; candidate: Candidate };

/** The audits that still need an auditor, and the one being worked on (SRS FR-SCH-01 to 08). */
export function AllocationScreen({ list, audit }: { list: AllocationList; audit: AllocationDetail | null }) {
  if (!audit) {
    return (
      <>
        <PageHead title={HEAD[0]} description={HEAD[1]} />
        <Panel raw>
          <Empty icon="circle-check" title="Every audit has an auditor" description="Audits arrive here once the advance is received." />
        </Panel>
      </>
    );
  }
  return (
    <>
      <PageHead title={HEAD[0]} description={HEAD[1]} />
      <div className="cols">
        <div className="c4 stack">
          <Waiting items={list.items} current={audit.auditId} />
        </div>
        {/* The key resets the tab and any open form when another audit is chosen. */}
        <AuditPane key={audit.auditId} audit={audit} />
      </div>
    </>
  );
}

function Waiting({ items, current }: { items: AllocationListItem[]; current: string }) {
  return (
    <Panel title="Need an auditor" raw right={<span className="cnt">{items.length}</span>}>
      <div className="li">
        {items.length ? (
          items.map((item) => (
            <Link
              key={item.auditId}
              href={`/allocation/${item.auditId}`}
              aria-current={item.auditId === current ? "page" : undefined}
              style={item.auditId === current ? { background: "var(--tint)" } : undefined}
            >
              <span className="cell">
                <b>{item.facilityName}</b>
                <small>
                  {item.companyName}, {item.schemeName}
                </small>
              </span>
              {item.stage === "Offered" ? <Pill>Offered</Pill> : item.stage === "SetDates" ? <span className="tag">Set dates</span> : null}
            </Link>
          ))
        ) : (
          <Empty icon="circle-check" title="All allocated" description="Nothing waiting." />
        )}
      </div>
    </Panel>
  );
}

/** The first day as this person may see it: plain, marked secret, or sealed. */
function FirstDay({ audit }: { audit: AllocationDetail }) {
  const { date, communication } = audit;
  if (!date.set) return <span className="muted">Not set</span>;
  if (date.sealed) {
    return (
      <span className="seal" title="The exact date is hidden from your role until the auditor checks in">
        <Icon name="lock" />
        <i>{communication === "SemiAnnounced" && date.windowFrom && date.windowTo ? `${shortDay(date.windowFrom)} to ${shortDay(date.windowTo)}` : "Sealed until check-in"}</i>
      </span>
    );
  }
  if (communication !== "Announced") {
    return (
      <span className="secret num nw" title="Secret date. Do not share it with the client or Sales">
        <Icon name="lock" />
        {formatDate(date.firstDay)}
      </span>
    );
  }
  return <span className="num nw">{formatDate(date.firstDay)}</span>;
}

function AuditPane({ audit }: { audit: AllocationDetail }) {
  const toast = useToast();
  const offerDialogs = useOfferDialogs();
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const [tab, setTab] = useState<"y" | "n">("y");
  const close = () => setDialog(null);
  const saved = (message: string) => {
    close();
    toast(message);
  };

  const waiting = audit.status === "ReadyToSchedule";
  const open = audit.openOffer;
  const booked = audit.offers.find((offer) => offer.status === "Accepted");
  const eligible = audit.candidates.filter((candidate) => candidate.eligible);
  const others = audit.candidates.filter((candidate) => !candidate.eligible);
  const range = rangeText(audit.date);
  const blocked = open ? WAITING : undefined;

  return (
    <div className="c8 stack">
      <Panel>
        <div className="row wrap top">
          <div className="cell" style={{ flex: "1 1 260px" }}>
            <b style={{ fontSize: 17 }}>{audit.facilityName}</b>
            <small>{audit.companyLegalName}</small>
          </div>
          {/* Someone who may not see a sealed date may not replace it either. */}
          {waiting && audit.can.setDates && (!audit.date.set || audit.edit) ? (
            <Button
              kind={audit.date.set ? "" : "p"}
              icon="calendar"
              disabled={Boolean(open)}
              title={open ? "Withdraw the open offer before changing the dates" : undefined}
              onClick={() => setDialog({ kind: "dates" })}
            >
              {audit.date.set ? "Change dates" : "Set audit dates"}
            </Button>
          ) : null}
        </div>
        <div style={{ height: 16 }} />
        <DescriptionList
          items={[
            ["Audit", audit.number],
            ["Scheme", audit.schemeName],
            ["Type", audit.communication ? <Pill>{COMMUNICATION_LABELS[audit.communication]}</Pill> : "Not set"],
            ["First day", <FirstDay key="d" audit={audit} />],
            ...(range ? ([["Date range", range]] as [string, string][]) : []),
            ["Man-days", audit.manDays],
            ["City", audit.city],
            ...(audit.communication === "Announced" ? ([["Client confirmed", audit.clientConfirmed ? "Yes" : "Not yet"]] as [string, string][]) : []),
          ]}
        />
      </Panel>

      {!waiting ? (
        <Note kind={audit.status === "Scheduled" ? "ok" : "warn"}>
          {audit.status === "Scheduled" ? `Scheduled${booked ? ` with ${booked.auditorName}` : ""}. Nothing more to allocate.` : "This audit was cancelled."}
        </Note>
      ) : null}

      {waiting && open ? (
        <Note kind="warn" icon="hourglass">
          <b>{open.auditorName}</b> has this offer until {formatDate(open.expiresAt)}.{" "}
          {audit.can.updateOffers ? (
            <>
              <button type="button" className="lk" onClick={() => offerDialogs.withdraw(open)}>
                Withdraw it
              </button>{" "}
              to offer it to someone else, or{" "}
              <button type="button" className="lk" onClick={() => offerDialogs.reply(open)}>
                record their reply
              </button>
              .
            </>
          ) : null}
        </Note>
      ) : null}

      {!waiting ? null : !audit.date.set ? (
        <Panel title="Eligible auditors" raw>
          <Empty icon="calendar-plus" title="Set the dates first" description="Eligibility depends on qualifications, leave and other audits on those days." />
        </Panel>
      ) : (
        <Panel raw footer={<span className="muted small">Ranked by distance, language and cost. You can choose a lower rank, but the rules cannot be skipped.</span>}>
          <Tabs
            value={tab}
            tabs={[
              ["y", "Eligible", eligible.length],
              ["n", "Not eligible", others.length],
            ]}
            onChange={setTab}
          />
          {tab === "n" ? (
            <div className="li">
              {others.length ? (
                others.map((candidate) => (
                  <div key={candidate.auditorId}>
                    <Avatar name={candidate.name} size="sm" />
                    <span className="cell">
                      <b>{candidate.name}</b>
                      {candidate.rules
                        .filter((rule) => !rule.passed)
                        .map((rule) => (
                          <small key={rule.rule} className="bad-t">
                            {rule.detail === "Not passed" ? `Not passed: ${rule.rule.toLowerCase()}` : rule.detail}
                          </small>
                        ))}
                    </span>
                    <Pill>{candidate.employment}</Pill>
                  </div>
                ))
              ) : (
                <Empty icon="circle-check" title="Nobody was excluded" description="Every active auditor passes the checks for this audit." />
              )}
            </div>
          ) : (
            <div className="li">
              {eligible.length ? (
                eligible.map((candidate, index) => (
                  <div key={candidate.auditorId} style={{ flexWrap: "wrap" }}>
                    <b className="num muted" style={{ width: 20 }}>
                      {index + 1}
                    </b>
                    <Avatar name={candidate.name} />
                    <span className="cell" style={{ flex: "1 1 170px" }}>
                      <b>
                        <Link href={`/auditors/${candidate.auditorId}`} style={{ color: "inherit" }}>
                          {candidate.name}
                        </Link>
                      </b>
                      <small>
                        {candidate.employment}
                        {candidate.firmName ? `, ${candidate.firmName}` : ""}
                        {candidate.earlierReply ? `. ${candidate.earlierReply} this offer` : ""}
                      </small>
                      <small>
                        {candidate.speaksLocal ? `Speaks ${candidate.localLanguage ?? "English"}` : <span className="warn-t">Does not speak {candidate.localLanguage}</span>}
                      </small>
                    </span>
                    <span className="cell" style={{ flex: "0 0 112px" }}>
                      <span className="num">{candidate.distanceKm === null ? "Distance not known" : `${candidate.distanceKm.toLocaleString("en-IN")} km`}</span>
                      <small>from {candidate.baseCity}</small>
                    </span>
                    <span className="cell" style={{ flex: "0 1 104px" }}>
                      <span className="num">{money(candidate.cost)}</span>
                      <small>{candidate.type === "External" ? "fee" : "internal cost"}</small>
                    </span>
                    <button type="button" className="ib" aria-label={`Show the checks for ${candidate.name}`} title="Show the checks" onClick={() => setDialog({ kind: "rules", candidate })}>
                      <Icon name="list-checks" />
                    </button>
                    {audit.can.allocate ? (
                      <Button small kind={index ? "" : "p"} disabled={Boolean(open)} title={blocked} onClick={() => setDialog({ kind: "offer", candidate })}>
                        Send offer
                      </Button>
                    ) : null}
                  </div>
                ))
              ) : (
                <Empty icon="user-x" title="Nobody is eligible on these dates" description="Try other dates, or check why auditors were excluded." />
              )}
            </div>
          )}
        </Panel>
      )}

      {audit.offers.length ? (
        <Panel title="Offers for this audit" raw>
          <div className="li">
            {audit.offers.map((offer) => (
              <OfferRow key={offer.id} offer={offer} />
            ))}
          </div>
        </Panel>
      ) : null}

      {dialog?.kind === "dates" ? <DatesForm audit={audit} onClose={close} onSaved={saved} /> : null}
      {dialog?.kind === "offer" ? <SendOfferForm audit={audit} candidate={dialog.candidate} onClose={close} onSaved={saved} /> : null}
      {dialog?.kind === "rules" ? <RulesBox audit={audit} candidate={dialog.candidate} onClose={close} /> : null}
      {offerDialogs.element}
    </div>
  );
}

function OfferRow({ offer }: { offer: OfferLine }) {
  return (
    <div>
      <Avatar name={offer.auditorName} size="sm" />
      <span className="cell">
        <b>{offer.auditorName}</b>
        <small>
          {formatDate(offer.sentOn)}
          {offer.reason ? `. ${offer.reason}` : ""}
        </small>
      </span>
      <Pill>{offer.status}</Pill>
    </div>
  );
}
