import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { getProfile, isAuditor } from "@/lib/auth";
import type { MyVisits } from "@/lib/scheduling-types";
import { CheckInScreen } from "./check-in-screen";

export const metadata: Metadata = { title: "Check in" };

async function CheckInContent() {
  if (!isAuditor(await getProfile())) {
    return <NoAccess />;
  }

  const visits = await authedApi<MyVisits>("/my-work/visits");
  return visits.ok ? <CheckInScreen visits={visits.data} /> : <Note kind="bad">{visits.problem.detail}</Note>;
}

export default function CheckInPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CheckInContent />
    </Suspense>
  );
}
