"use client";

import Link from "next/link";
import { useState } from "react";
import { useToast } from "@/components/overlay";
import { Button, Empty, Icon, LinkButton, PageHead, Panel } from "@/components/ui";
import { formatDate } from "@/lib/format";
import type { MyVisit, MyVisits } from "@/lib/scheduling-types";
import { timeOf } from "../visits/visit-model";
import { CheckDialog, VisitPill } from "../visits/visit-parts";

const moment = (iso: string | null) => `${formatDate(iso)}, ${timeOf(iso)}`;

/** Where the auditor arrives and leaves: the audit they are at, the ones due today, and earlier visits. */
export function CheckInScreen({ visits }: { visits: MyVisits }) {
  const toast = useToast();
  const [dialog, setDialog] = useState<{ audit: MyVisit; out: boolean } | null>(null);
  const { onSite, due, next, earlier } = visits;

  return (
    <>
      <PageHead title="Check in" description="Records your time and location at the site." />
      <div className="stack">
        {onSite.map((audit) => (
          <div key={audit.auditId} className="bigact">
            <div>
              <h2>On site at {audit.facilityName}</h2>
              <p>Checked in {moment(audit.checkInAt)}</p>
            </div>
            <Button kind="p" icon="log-out" onClick={() => setDialog({ audit, out: true })}>
              Check out
            </Button>
          </div>
        ))}
        {due.map((audit) => (
          <div key={audit.auditId} className="bigact">
            <div>
              <h2>{audit.facilityName}</h2>
              <p>
                {audit.companyName}, {audit.number}
              </p>
            </div>
            <Button kind="p" icon="map-pin" onClick={() => setDialog({ audit, out: false })}>
              Check in
            </Button>
          </div>
        ))}
        {onSite.length || due.length ? null : (
          <div className="pn">
            <Empty
              icon="map-pin"
              title="No audit today"
              description={next ? `Next: ${next.facilityName}, ${formatDate(next.firstDay)}.` : "Check-in opens on the day of a booked audit."}
            >
              <LinkButton href="/booked">See booked audits</LinkButton>
            </Empty>
          </div>
        )}
        <Panel title="Earlier visits" raw>
          {earlier.length ? (
            <div className="li">
              {earlier.map((audit) => (
                <Link key={audit.auditId} href={`/visits/${audit.auditId}`}>
                  <Icon name="map-pin" />
                  <span className="cell sp">
                    <b>{audit.facilityName}</b>
                    <small>
                      {moment(audit.checkInAt)}
                      {audit.checkOutAt ? ` to ${moment(audit.checkOutAt)}` : ", still on site"}
                    </small>
                  </span>
                  <VisitPill state={audit.state} radius={visits.radiusMetres} />
                </Link>
              ))}
            </div>
          ) : (
            <Empty icon="map-pin" title="No visits yet" description="Your check-ins appear here." />
          )}
        </Panel>
      </div>
      {dialog ? (
        <CheckDialog
          site={dialog.audit}
          out={dialog.out}
          radius={visits.radiusMetres}
          onClose={() => setDialog(null)}
          onSaved={(message) => {
            setDialog(null);
            toast(message);
          }}
        />
      ) : null}
    </>
  );
}
