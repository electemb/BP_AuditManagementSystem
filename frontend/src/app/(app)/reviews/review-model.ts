import type { AuditReview, ReviewStatus } from "@/lib/scheduling-types";

export const REVIEW_LABELS: Record<ReviewStatus, string> = { InReview: "In review", Returned: "Returned", Approved: "Approved" };

export type ReferenceValues = { reference: string; link: string };

/** The form starts at the address of the portal, so only the rest has to be pasted. */
export const referenceValues = ({ portal }: AuditReview): ReferenceValues => ({
  reference: portal.reference ?? "",
  link: portal.link ?? (portal.portalUrl ? `${portal.portalUrl}/` : ""),
});

export function checkReference(values: ReferenceValues): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.reference.trim()) errors.reference = "Enter the reference.";
  if (!/^https?:\/\/\S+$/i.test(values.link.trim())) errors.link = "Enter a web address that starts with https://.";
  return errors;
}
