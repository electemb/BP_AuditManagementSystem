import type { Qualification } from "@/lib/auditor-types";
import { daysUntil, formatDate, plural } from "@/lib/format";

/** One tag per qualification. An expired one is red, one about to end is amber. */
export function QualificationTags({ qualifications }: { qualifications: Qualification[] }) {
  if (!qualifications.length) return <span className="muted">None</span>;
  return (
    <span className="row wrap" style={{ gap: 4 }}>
      {qualifications.map((item) => (
        <span
          key={item.id}
          className="tag"
          title={`Valid to ${formatDate(item.validTo)}`}
          style={item.status === "Valid" ? undefined : { color: `var(--${item.status === "Expired" ? "bad" : "warn"})`, borderColor: "currentColor" }}
        >
          {item.schemeName}
          {item.status === "Expired" ? ", expired" : item.status === "Expiring" ? `, ${plural(daysUntil(item.validTo), "day")} left` : ""}
        </span>
      ))}
    </span>
  );
}
