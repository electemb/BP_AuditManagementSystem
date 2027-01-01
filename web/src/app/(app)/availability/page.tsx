import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { getProfile, isAuditor } from "@/lib/auth";
import type { Auditor, AuditorOptions } from "@/lib/auditor-types";
import type { MyWork } from "@/lib/scheduling-types";
import { MyDatesScreen } from "./dates-screen";

export const metadata: Metadata = { title: "My dates" };

async function MyDatesContent() {
  if (!isAuditor(await getProfile())) {
    return <NoAccess />;
  }

  const [auditor, options, work] = await Promise.all([authedApi<Auditor>("/auditors/me"), authedApi<AuditorOptions>("/auditors/options"), authedApi<MyWork>("/my-work")]);
  const failed = [auditor, options, work].find((result) => !result.ok);
  if (!auditor.ok || !options.ok || !work.ok) {
    return <Note kind="bad">{failed && !failed.ok ? failed.problem.detail : "This page could not be loaded."}</Note>;
  }

  return <MyDatesScreen auditor={auditor.data} options={options.data} booked={work.data.booked} />;
}

export default function MyDatesPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <MyDatesContent />
    </Suspense>
  );
}
