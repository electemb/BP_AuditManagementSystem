"use client";

import { useRouter } from "next/navigation";
import { Cell, Muted } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import type { ClientOptions, ClientRights, Facility } from "@/lib/client-types";
import type { FacilityDialog } from "./facility-form";

/** The facilities list, used on its own page and on a company's Facilities tab. */
export function FacilitiesGrid({
  facilities,
  options,
  rights,
  onDialog,
  withinCompany,
}: {
  facilities: Facility[];
  options: ClientOptions;
  rights: ClientRights;
  onDialog: (dialog: FacilityDialog) => void;
  /** On a company's page the company column and the city and type filters add nothing. */
  withinCompany?: boolean;
}) {
  const router = useRouter();
  const portalId = (facility: Facility, scheme: string) => facility.portalIds.find((id) => id.schemeCode === scheme)?.value ?? "";

  const columns: GridColumn<Facility>[] = [
    {
      key: "name",
      label: "Facility",
      value: (f) => `${f.name} ${f.companyName}`,
      render: (f) => <Cell title={f.name} sub={withinCompany ? null : f.companyName} />,
    },
    { key: "city", label: "City", value: (f) => f.city ?? "" },
    { key: "type", label: "Type", value: (f) => f.type ?? "" },
    { key: "workers", label: "Workers", right: true, value: (f) => f.workers, render: (f) => f.workers.toLocaleString("en-IN") },
    { key: "wastewater", label: "Wastewater", value: (f) => (f.wastewaterTreatedOnSite ? "Treated on site" : "None") },
    ...options.schemes
      .filter((scheme) => scheme.isLive)
      .map(
        (scheme): GridColumn<Facility> => ({
          key: `portal-${scheme.code}`,
          label: scheme.portalName,
          value: (f) => portalId(f, scheme.code),
          render: (f) => (portalId(f, scheme.code) ? <span className="num nw">{portalId(f, scheme.code)}</span> : <Muted>Not registered</Muted>),
        }),
      ),
  ];

  return (
    <Grid
      name="Facilities"
      rows={facilities}
      rowId={(facility) => facility.id}
      columns={columns}
      placeholder={withinCompany ? "Search facility or portal ID" : "Search facility, company or portal ID"}
      sort={["name", 1]}
      filters={
        withinCompany
          ? []
          : [
              { key: "city", label: "City" },
              { key: "type", label: "Type" },
            ]
      }
      actions={(facility) => [
        { label: "View facility", icon: "eye", onSelect: () => router.push(`/facilities/${facility.id}`) },
        rights.update && { label: "Edit facility", icon: "pencil", onSelect: () => onDialog({ kind: "edit", facility }) },
        rights.remove && { label: "Delete facility", icon: "trash-2", danger: true, onSelect: () => onDialog({ kind: "delete", facility }) },
      ]}
      onOpen={(facility) => router.push(`/facilities/${facility.id}`)}
      empty={["factory", "No facilities yet", withinCompany ? "Add the factories this company owns." : "Add a factory to a company to see it here."]}
    />
  );
}
