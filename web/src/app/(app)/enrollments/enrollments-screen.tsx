"use client";

import { useState } from "react";
import { Button, LinkButton, PageHead } from "@/components/ui";
import type { ClientOptions, ClientRights, EnrollmentListItem } from "@/lib/client-types";
import { EnrollmentDialogs, type EnrollmentDialog, type EnrollmentLookups } from "./enrollment-dialogs";
import { EnrollmentsGrid } from "./enrollments-grid";

export function EnrollmentsScreen({
  enrollments,
  options,
  lookups,
  rights,
}: {
  enrollments: EnrollmentListItem[];
  options: ClientOptions;
  lookups: EnrollmentLookups;
  rights: ClientRights;
}) {
  const [dialog, setDialog] = useState<EnrollmentDialog | null>(null);
  return (
    <>
      <PageHead
        title="Enrollments"
        description="Audit requests, from application to a Go or No-go decision."
        actions={
          rights.create ? (
            <>
              <Button icon="link" onClick={() => setDialog({ kind: "link" })}>
                Send link to client
              </Button>
              <LinkButton kind="p" icon="plus" href="/enrollments/new">
                New enrollment
              </LinkButton>
            </>
          ) : null
        }
      />
      <EnrollmentsGrid enrollments={enrollments} rights={rights} onDialog={setDialog} />
      <EnrollmentDialogs dialog={dialog} options={options} lookups={lookups} onDialog={setDialog} onClose={() => setDialog(null)} />
    </>
  );
}
