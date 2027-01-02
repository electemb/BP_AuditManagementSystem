import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, canAll, getProfile } from "@/lib/auth";
import type { AuditCalendar } from "@/lib/scheduling-types";
import { CalendarScreen } from "./calendar-screen";

export const metadata: Metadata = { title: "Calendar" };

async function CalendarContent() {
  const profile = await getProfile();
  if (!canAll(profile, PERMISSIONS.readScheduling)) {
    return <NoAccess />;
  }
  const calendar = await authedApi<AuditCalendar>("/audits/calendar");
  return calendar.ok ? (
    <CalendarScreen calendar={calendar.data} linkAuditors={canAll(profile, PERMISSIONS.readPool)} />
  ) : (
    <Note kind="bad">{calendar.problem.detail}</Note>
  );
}

export default function CalendarPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CalendarContent />
    </Suspense>
  );
}
