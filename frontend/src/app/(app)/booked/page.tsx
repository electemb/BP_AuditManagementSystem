import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { DescriptionList, Empty, Icon, LinkButton, NoAccess, Note, PageHead, PageSkeleton, Panel, Pill } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { getProfile, isAuditor } from "@/lib/auth";
import { formatDate, plural, relativeDay } from "@/lib/format";
import type { MyAudit, MyWork } from "@/lib/scheduling-types";
import { AUDIT_STATUS_LABELS } from "../visits/visit-model";
import { COMMUNICATION_LABELS } from "../allocation/allocation-model";
import { BookedActions } from "./booked-actions";

export const metadata: Metadata = { title: "Booked" };

const days = (audit: MyAudit) => (audit.firstDay === audit.lastDay ? formatDate(audit.firstDay) : `${formatDate(audit.firstDay)} to ${formatDate(audit.lastDay)}`);

/** The audits the auditor has accepted, soonest first. They see the exact day, even when the client does not. */
async function BookedContent() {
  if (!isAuditor(await getProfile())) {
    return <NoAccess />;
  }

  const work = await authedApi<MyWork>("/my-work");
  if (!work.ok) {
    return <Note kind="bad">{work.problem.detail}</Note>;
  }

  const { booked, toComplete, closed, conductAccepted, today, checkInRadiusMetres } = work.data;
  return (
    <>
      <PageHead
        title="Booked"
        description={booked.length ? `${plural(booked.length, "audit")} ahead.` : undefined}
        actions={
          <LinkButton href="/availability" icon="calendar-days">
            My dates
          </LinkButton>
        }
      />
      <div className="stack">
        {conductAccepted ? null : (
          <Note kind="warn">
            Accept the code of conduct to get new offers. <Link href="/code-of-conduct">Read and accept</Link>
          </Note>
        )}
        {booked.length ? (
          booked.map((audit) => (
            <section key={audit.auditId} className="pn">
              <div className="oc">
                <div className="row top">
                  <div className="cell sp">
                    <b style={{ fontSize: 18 }}>{audit.facilityName}</b>
                    <small>
                      {audit.companyName}, {audit.schemeName}
                    </small>
                  </div>
                  {audit.status === "InProgress" ? <Pill tone="info">On site</Pill> : <Pill>{audit.status}</Pill>}
                </div>
                <DescriptionList
                  items={[
                    [
                      "Date",
                      <span key="date">
                        <b>{days(audit)}</b>
                        <br />
                        <span className="muted">{relativeDay(audit.firstDay)}</span>
                      </span>,
                    ],
                    ["Venue", audit.address ?? "Not on file"],
                    ["Type", <Pill key="type">{COMMUNICATION_LABELS[audit.communication]}</Pill>],
                    ["Man-days", audit.manDays],
                  ]}
                />
                {audit.communication === "Announced" ? null : (
                  <Note kind="warn" icon="lock">
                    Secret date. Do not contact the site.
                  </Note>
                )}
                <BookedActions audit={audit} today={today} radius={checkInRadiusMetres} />
              </div>
            </section>
          ))
        ) : (
          <div className="pn">
            <Empty icon="calendar-check" title="Nothing booked" description="Audits appear here after you accept an offer.">
              <LinkButton href="/my-offers">See offers</LinkButton>
            </Empty>
          </div>
        )}
        <AuditLinks title="Needs your update" audits={toComplete} />
        <AuditLinks title="Closed" audits={closed} />
      </div>
    </>
  );
}

function AuditLinks({ title, audits }: { title: string; audits: MyWork["toComplete"] }) {
  return audits.length ? (
    <Panel title={title} raw>
      <div className="li">
        {audits.map((audit) => (
          <Link key={audit.auditId} href={`/visits/${audit.auditId}`} style={{ flexWrap: "wrap" }}>
            <span className="cell" style={{ flex: "1 1 200px" }}>
              <b>{audit.facilityName}</b>
              <small>
                {audit.companyName}, {audit.schemeName}
              </small>
            </span>
            <span className="num nw">{formatDate(audit.firstDay)}</span>
            <Pill>{AUDIT_STATUS_LABELS[audit.status]}</Pill>
            <Icon name="chevron-right" />
          </Link>
        ))}
      </div>
    </Panel>
  ) : null;
}

export default function BookedPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <BookedContent />
    </Suspense>
  );
}
