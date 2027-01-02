import type { Scheme } from "@/lib/scheduling-types";

export type SchemeValues = {
  name: string;
  portalName: string;
  portalUrl: string;
  facilityIdLabel: string;
  qualification: string;
  status: string;
  lateAfterDays: string;
  reviewRequired: boolean;
  storesReport: boolean;
  severities: { name: string; days: string }[];
  stages: { name: string }[];
};

export const schemeValues = (scheme: Scheme | null): SchemeValues =>
  scheme
    ? {
        name: scheme.name,
        portalName: scheme.portalName,
        portalUrl: scheme.portalUrl,
        facilityIdLabel: scheme.facilityIdLabel,
        qualification: scheme.qualification,
        status: scheme.status,
        lateAfterDays: String(scheme.lateAfterDays),
        reviewRequired: scheme.reviewRequired,
        storesReport: scheme.storesReport,
        severities: scheme.severities.map(({ name, days }) => ({ name, days: String(days) })),
        stages: scheme.stages.map((name) => ({ name })),
      }
    : {
        name: "",
        portalName: "",
        portalUrl: "",
        facilityIdLabel: "",
        qualification: "",
        status: "Draft",
        lateAfterDays: "5",
        reviewRequired: true,
        storesReport: false,
        severities: [
          { name: "Major", days: "60" },
          { name: "Minor", days: "90" },
        ],
        stages: [{ name: "Reference created" }, { name: "Submitted" }, { name: "Published" }],
      };

const isDays = (value: string) => /^\d+$/.test(value.trim()) && Number(value) >= 1 && Number(value) <= 365;

/** Messages for the names in a list: each is needed, and none is used twice. */
function checkNames(list: string, rows: { name: string }[], missing: string, errors: Record<string, string>) {
  const seen = new Set<string>();
  rows.forEach((row, index) => {
    const name = row.name.trim().toLowerCase();
    if (!name) errors[`${list}.${index}.name`] = missing;
    else if (seen.has(name)) errors[`${list}.${index}.name`] = "This name is used twice.";
    seen.add(name);
  });
}

export function checkScheme(values: SchemeValues): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.name.trim()) errors.name = "Enter the name of the scheme.";
  if (!values.portalName.trim()) errors.portalName = "Enter the name of the portal.";
  if (!/^https?:\/\/\S+$/i.test(values.portalUrl.trim())) errors.portalUrl = "Enter a web address that starts with https://.";
  if (!values.facilityIdLabel.trim()) errors.facilityIdLabel = "Enter what the portal calls it.";
  if (!values.qualification.trim()) errors.qualification = "Enter the qualification.";
  if (!isDays(values.lateAfterDays)) errors.lateAfterDays = "Enter 1 to 365 days.";
  if (!values.severities.length) errors.severities = "Add at least one severity.";
  checkNames("severities", values.severities, "Enter the severity.", errors);
  values.severities.forEach((row, index) => {
    if (!isDays(row.days)) errors[`severities.${index}.days`] = "Enter 1 to 365 days.";
  });
  if (values.stages.length < 2) errors.stages = "Add at least two stages. The last one is the published report.";
  checkNames("stages", values.stages, "Enter the stage.", errors);
  return errors;
}
