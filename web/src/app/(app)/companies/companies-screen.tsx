"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { Cell, Muted } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { Button, PageHead, Pill, Who } from "@/components/ui";
import type { ClientOptions, ClientRights, CompanyListItem } from "@/lib/client-types";
import { formatDate } from "@/lib/format";
import { FacilityDialogs, type FacilityDialog } from "../facilities/facility-form";
import { CompanyDialogs, type CompanyDialog } from "./company-forms";

export const REGION_NAMES = { India: "India", EuropeanUnion: "European Union" } as const;

const COLUMNS: GridColumn<CompanyListItem>[] = [
  { key: "name", label: "Company", value: (c) => `${c.tradeName} ${c.legalName}`, render: (c) => <Cell title={c.tradeName} sub={c.legalName} /> },
  { key: "tax", label: "GSTIN or tax ID", value: (c) => c.taxId ?? "", render: (c) => <span className="num nw">{c.taxId}</span> },
  { key: "location", label: "Location", value: (c) => [c.city, c.country].filter(Boolean).join(", ") },
  { key: "country", label: "Country", hidden: true, value: (c) => c.country },
  { key: "facilities", label: "Facilities", right: true, value: (c) => c.facilityCount },
  { key: "risk", label: "Risk", value: (c) => c.risk, render: (c) => <Pill tone={c.risk === "Low" ? "ok" : c.risk === "High" ? "bad" : undefined}>{c.risk}</Pill> },
  { key: "status", label: "Status", value: (c) => c.status, render: (c) => <Pill>{c.status}</Pill> },
  { key: "owner", label: "Owner", value: (c) => c.ownerName ?? "", render: (c) => (c.ownerName ? <Who name={c.ownerName} /> : <Muted>Not assigned</Muted>) },
  { key: "region", label: "Data region", hidden: true, value: (c) => REGION_NAMES[c.dataRegion] },
  { key: "since", label: "Client since", hidden: true, value: (c) => c.clientSince, render: (c) => <span className="num nw">{formatDate(c.clientSince)}</span> },
];

const SEGMENTS = [
  { label: "All" },
  { label: "Factories", test: (c: CompanyListItem) => c.relationship === "Factory" },
  { label: "Paying brands", test: (c: CompanyListItem) => c.relationship === "Brand" },
  { label: "KYC expiring", test: (c: CompanyListItem) => c.kycExpiring },
];

export function CompaniesScreen({ companies, options, rights }: { companies: CompanyListItem[]; options: ClientOptions; rights: ClientRights }) {
  const [dialog, setDialog] = useState<CompanyDialog | null>(null);
  const [facilityDialog, setFacilityDialog] = useState<FacilityDialog | null>(null);
  const router = useRouter();

  return (
    <>
      <PageHead
        title="Companies"
        description="Legal entities, their facilities and the brands that pay for audits."
        actions={
          rights.create ? (
            <Button kind="p" icon="plus" onClick={() => setDialog({ kind: "add" })}>
              Add company
            </Button>
          ) : null
        }
      />
      <Grid
        name="Companies"
        rows={companies}
        rowId={(company) => company.id}
        columns={COLUMNS}
        placeholder="Search name, GSTIN or city"
        sort={["name", 1]}
        segments={SEGMENTS}
        filters={[
          { key: "country", label: "Country" },
          { key: "risk", label: "Risk" },
          { key: "owner", label: "Owner" },
        ]}
        actions={(company) => [
          { label: "View company", icon: "eye", onSelect: () => router.push(`/companies/${company.id}`) },
          rights.update && { label: "Edit company", icon: "pencil", onSelect: () => setDialog({ kind: "edit", company }) },
          rights.create && company.relationship === "Factory" && { label: "Add facility", icon: "factory", onSelect: () => setFacilityDialog({ kind: "add", companyId: company.id }) },
          rights.remove && {
            label: "Delete company",
            icon: "trash-2",
            danger: true,
            onSelect: () => setDialog({ kind: "delete", company, facilityCount: company.facilityCount }),
          },
        ]}
        onOpen={(company) => router.push(`/companies/${company.id}`)}
        empty={["building-2", "No companies yet", "Add the first client to start enrolling its facilities."]}
      />
      <CompanyDialogs dialog={dialog} options={options} userId={rights.userId} canUpdate={rights.update} onClose={() => setDialog(null)} />
      <FacilityDialogs dialog={facilityDialog} options={options} onClose={() => setFacilityDialog(null)} />
    </>
  );
}
