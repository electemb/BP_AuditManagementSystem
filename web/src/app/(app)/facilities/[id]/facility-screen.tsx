"use client";

import Link from "next/link";
import { useState } from "react";
import { Muted } from "@/components/data";
import { Button, DescriptionList, Icon, LinkButton, PageHead, Panel } from "@/components/ui";
import type { ClientOptions, ClientRights, Facility } from "@/lib/client-types";
import { formatDate } from "@/lib/format";
import { FacilityDialogs, type FacilityDialog } from "../facility-form";

export function FacilityScreen({ facility, options, rights }: { facility: Facility; options: ClientOptions; rights: ClientRights }) {
  const [dialog, setDialog] = useState<FacilityDialog | null>(null);
  const schemes = options.schemes.filter((scheme) => scheme.isLive || facility.portalIds.some((id) => id.schemeCode === scheme.code));
  const hasPin = facility.latitude !== null && facility.longitude !== null;

  return (
    <>
      <PageHead
        title={facility.name}
        crumbs={[["Facilities", "/facilities"]]}
        description={<Link href={`/companies/${facility.companyId}`}>{facility.companyName}</Link>}
        actions={
          <>
            {rights.update ? (
              <Button icon="pencil" onClick={() => setDialog({ kind: "edit", facility })}>
                Edit
              </Button>
            ) : null}
            {rights.remove ? (
              <Button kind="d" icon="trash-2" onClick={() => setDialog({ kind: "delete", facility })}>
                Delete
              </Button>
            ) : null}
            {rights.enroll ? (
              <LinkButton kind="p" href={`/enrollments/new?facility=${facility.id}`}>
                New enrollment
              </LinkButton>
            ) : null}
          </>
        }
      />
      <div className="cols">
        <div className="c8 stack">
          <Panel title="Facility details">
            <DescriptionList
              items={[
                ["Type", facility.type],
                ["Products", facility.products],
                ["Workers", facility.workers.toLocaleString("en-IN")],
                ["Man-days for an audit", facility.manDays],
                [
                  "Processes",
                  facility.processes.length ? (
                    <span className="row wrap" style={{ gap: 6 }}>
                      {facility.processes.map((process) => (
                        <span key={process} className="tag">
                          {process}
                        </span>
                      ))}
                    </span>
                  ) : null,
                ],
                ["Wastewater treated on site", facility.wastewaterTreatedOnSite ? "Yes" : "No"],
                ...schemes.map((scheme): [string, React.ReactNode] => {
                  const id = facility.portalIds.find((item) => item.schemeCode === scheme.code)?.value;
                  return [scheme.facilityIdLabel, id ? <span className="num">{id}</span> : <Muted>Not registered</Muted>];
                }),
              ]}
            />
          </Panel>
        </div>
        <div className="c4 stack">
          <Panel title="Location">
            <div className="stack">
              <div>
                {facility.address}
                <br />
                {[facility.city, facility.postalCode].filter(Boolean).join(" ")}
              </div>
              {hasPin ? (
                <>
                  <div className="num soft">
                    {facility.latitude}, {facility.longitude}
                  </div>
                  <div>
                    <a className="b sm" target="_blank" rel="noopener" href={`https://www.google.com/maps?q=${facility.latitude},${facility.longitude}`}>
                      <Icon name="map-pin" />
                      <span>Open in Maps</span>
                    </a>
                  </div>
                </>
              ) : (
                <Muted>No location pin recorded.</Muted>
              )}
            </div>
          </Panel>
          <Panel title="Dates to avoid" raw={facility.blackouts.length > 0}>
            {facility.blackouts.length ? (
              <div className="li">
                {facility.blackouts.map((row) => (
                  <div key={`${row.startsOn}-${row.endsOn}-${row.reason}`}>
                    <Icon name="calendar-off" />
                    <span className="cell">
                      <b>
                        {formatDate(row.startsOn)} to {formatDate(row.endsOn)}
                      </b>
                      {row.reason ? <small>{row.reason}</small> : null}
                    </span>
                  </div>
                ))}
              </div>
            ) : (
              <p className="muted">No holidays or shutdowns recorded.</p>
            )}
          </Panel>
        </div>
      </div>
      <FacilityDialogs dialog={dialog} options={options} onClose={() => setDialog(null)} afterDelete="/facilities" />
    </>
  );
}
