"use client";

import { useState } from "react";
import { Button, PageHead } from "@/components/ui";
import type { ClientOptions, ClientRights, Facility } from "@/lib/client-types";
import { FacilitiesGrid } from "./facilities-grid";
import { FacilityDialogs, type FacilityDialog } from "./facility-form";

export function FacilitiesScreen({ facilities, options, rights }: { facilities: Facility[]; options: ClientOptions; rights: ClientRights }) {
  const [dialog, setDialog] = useState<FacilityDialog | null>(null);
  return (
    <>
      <PageHead
        title="Facilities"
        description="Factories we audit, with their location pins and portal IDs."
        actions={
          rights.create ? (
            <Button kind="p" icon="plus" onClick={() => setDialog({ kind: "add" })}>
              Add facility
            </Button>
          ) : null
        }
      />
      <FacilitiesGrid facilities={facilities} options={options} rights={rights} onDialog={setDialog} />
      <FacilityDialogs dialog={dialog} options={options} onClose={() => setDialog(null)} />
    </>
  );
}
