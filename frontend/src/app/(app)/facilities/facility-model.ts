import type { Facility, Scheme } from "@/lib/client-types";

// What the facility fields hold while they are being edited, and how that becomes an API request.
// Shared by the facility form and the enrollment application, which enters a facility too.

export type FacilityInput = {
  companyId: string;
  name: string;
  type: string;
  products: string;
  workers: string;
  processes: string[];
  wastewaterTreatedOnSite: boolean;
  address: string;
  city: string;
  postalCode: string;
  latitude: string;
  longitude: string;
  /** Portal ID by scheme code. */
  portalIds: Record<string, string>;
  blackouts: { startsOn: string; endsOn: string; reason: string }[];
};

export type FacilityFields = Omit<FacilityInput, "companyId">;

export function blankFacility(schemes: Scheme[], facility?: Facility): FacilityFields {
  return {
    name: facility?.name ?? "",
    type: facility?.type ?? "",
    products: facility?.products ?? "",
    workers: facility?.workers.toString() ?? "",
    processes: facility?.processes ?? [],
    wastewaterTreatedOnSite: facility?.wastewaterTreatedOnSite ?? false,
    address: facility?.address ?? "",
    city: facility?.city ?? "",
    postalCode: facility?.postalCode ?? "",
    latitude: facility?.latitude?.toString() ?? "",
    longitude: facility?.longitude?.toString() ?? "",
    portalIds: Object.fromEntries(schemes.map((scheme) => [scheme.code, facility?.portalIds.find((id) => id.schemeCode === scheme.code)?.value ?? ""])),
    blackouts: facility?.blackouts.map((row) => ({ ...row, reason: row.reason ?? "" })) ?? [],
  };
}

const isNumber = (text: string) => text.trim() !== "" && !Number.isNaN(Number(text));

/** What the browser can check before asking the server. With <c>all</c>, empty required boxes are reported too. */
export function checkFacility(values: FacilityFields, all = false): Record<string, string> {
  const errors: Record<string, string> = {};
  if (all) {
    if (!values.name.trim()) errors.name = "Enter the facility name.";
    if (!values.type) errors.type = "Choose a facility type.";
    if (!values.products.trim()) errors.products = "Enter the products.";
    if (!values.processes.length) errors.processes = "Choose at least one process.";
    if (!values.address.trim()) errors.address = "Enter the address.";
    if (!values.city.trim()) errors.city = "Enter the city.";
    if (!values.postalCode.trim()) errors.postalCode = "Enter the PIN or postal code.";
  }
  if (!(Number(values.workers) >= 1)) errors.workers = "Enter the number of workers, 1 or more.";
  if (!isNumber(values.latitude)) errors.latitude = "Enter the latitude.";
  else if (Math.abs(Number(values.latitude)) > 90) errors.latitude = "Latitude is between -90 and 90.";
  if (!isNumber(values.longitude)) errors.longitude = "Enter the longitude.";
  else if (Math.abs(Number(values.longitude)) > 180) errors.longitude = "Longitude is between -180 and 180.";
  if (values.blackouts.some((row) => !row.startsOn || !row.endsOn)) errors.blackouts = "Enter a start and an end date on every row.";
  else if (values.blackouts.some((row) => row.endsOn < row.startsOn)) errors.blackouts = "An end date is before its start date.";
  return errors;
}

const numberOrNull = (text: string) => (isNumber(text) ? Number(text) : null);

/** The facility as the API expects it. */
export function facilityBody(input: FacilityFields, companyId: string) {
  return {
    companyId,
    name: input.name,
    type: input.type,
    products: input.products,
    workers: numberOrNull(input.workers) ?? 0,
    processes: input.processes,
    wastewaterTreatedOnSite: input.wastewaterTreatedOnSite,
    address: input.address,
    city: input.city,
    postalCode: input.postalCode,
    latitude: numberOrNull(input.latitude),
    longitude: numberOrNull(input.longitude),
    portalIds: Object.entries(input.portalIds).map(([schemeCode, value]) => ({ schemeCode, value: value.trim() || null })),
    blackouts: input.blackouts.map((row) => ({ ...row, reason: row.reason.trim() || null })),
  };
}
