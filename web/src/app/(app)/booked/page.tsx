import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { DescriptionList, Empty, Icon, LinkButton, NoAccess, Note, PageHead, PageSkeleton, Pill } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { getProfile, isAuditor } from "@/lib/auth";
import { formatDate, plural, relativeDay } from "@/lib/format";
import type { MyAudit, MyWork } from "@/lib/scheduling-types";
import { COMMUNICATION_LABELS } from "../allocation/allocation-model";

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

  const { booked, conductAccepted } = work.data;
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
                  <Pill>{audit.status}</Pill>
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
                {audit.latitude !== null && audit.longitude !== null ? (
                  <div className="row wrap">
                    <a className="b" target="_blank" rel="noopener noreferrer" href={`https://www.google.com/maps?q=${audit.latitude},${audit.longitude}`}>
                      <Icon name="navigation" />
                      Directions
                    </a>
                  </div>
                ) : null}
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
      </div>
    </>
  );
}

export default function BookedPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <BookedContent />
    </Suspense>
  );
}
