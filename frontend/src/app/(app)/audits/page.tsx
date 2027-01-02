import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, canAll, getProfile } from "@/lib/auth";
import type { AuditList } from "@/lib/scheduling-types";
import { AuditsScreen } from "./audits-screen";

export const metadata: Metadata = { title: "All audits" };

async function AuditsContent() {
  const profile = await getProfile();
  if (!canAll(profile, PERMISSIONS.readScheduling)) {
    return <NoAccess />;
  }
  const list = await authedApi<AuditList>("/audits");
  return list.ok ? <AuditsScreen list={list.data} /> : <Note kind="bad">{list.problem.detail}</Note>;
}

export default function AuditsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AuditsContent />
    </Suspense>
  );
}
