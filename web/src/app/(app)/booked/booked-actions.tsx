"use client";

import { useState } from "react";
import { useToast } from "@/components/overlay";
import { Button, Icon, LinkButton } from "@/components/ui";
import type { MyAudit } from "@/lib/scheduling-types";
import { CheckDialog } from "../visits/visit-parts";

/** What the auditor can do with a booked audit: open it, find the way, and check in or out when it is time. */
export function BookedActions({ audit, today, radius }: { audit: MyAudit; today: string; radius: number }) {
  const toast = useToast();
  const [checking, setChecking] = useState<"in" | "out" | null>(null);
  const onSite = audit.status === "InProgress";
  return (
    <div className="row wrap">
      <LinkButton href={`/visits/${audit.auditId}`}>Open audit</LinkButton>
      {audit.latitude !== null && audit.longitude !== null ? (
        <a className="b" target="_blank" rel="noopener noreferrer" href={`https://www.google.com/maps?q=${audit.latitude},${audit.longitude}`}>
          <Icon name="navigation" />
          Directions
        </a>
      ) : null}
      {!onSite && audit.firstDay <= today ? (
        <Button kind="p" icon="map-pin" onClick={() => setChecking("in")}>
          Check in
        </Button>
      ) : null}
      {onSite ? (
        <Button kind="p" icon="log-out" onClick={() => setChecking("out")}>
          Check out
        </Button>
      ) : null}
      {checking ? (
        <CheckDialog
          site={audit}
          out={checking === "out"}
          radius={radius}
          onClose={() => setChecking(null)}
          onSaved={(message) => {
            setChecking(null);
            toast(message);
          }}
        />
      ) : null}
    </div>
  );
}
