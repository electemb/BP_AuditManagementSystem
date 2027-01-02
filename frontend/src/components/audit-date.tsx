import type { AuditDateView, AuditStatus, Communication } from "@/lib/scheduling-types";
import { formatDate } from "@/lib/format";
import { Icon } from "./ui";

/** "12 Jan" from a date: short, for a range inside a badge. */
const shortDay = (iso: string) => formatDate(iso).slice(0, 6);

/** The first day of an audit as this person may see it: plain, marked secret, or sealed. */
export function AuditDate({ date, communication, status }: { date: AuditDateView; communication: Communication | null; status?: AuditStatus }) {
  if (!date.set) return <span className="muted">Not set</span>;
  if (date.sealed) {
    return (
      <span className="seal" title="The exact date is hidden from your role until the auditor checks in">
        <Icon name="lock" />
        <i>{communication === "SemiAnnounced" && date.windowFrom && date.windowTo ? `${shortDay(date.windowFrom)} to ${shortDay(date.windowTo)}` : "Sealed until check-in"}</i>
      </span>
    );
  }
  // Once the auditor has arrived the day is no longer a secret.
  const arrived = status !== undefined && status !== "ReadyToSchedule" && status !== "Scheduled" && status !== "Cancelled";
  if (communication !== "Announced" && !arrived) {
    return (
      <span className="secret num nw" title="Secret date. Do not share it with the client or Sales">
        <Icon name="lock" />
        {formatDate(date.firstDay)}
      </span>
    );
  }
  return <span className="num nw">{formatDate(date.firstDay)}</span>;
}
