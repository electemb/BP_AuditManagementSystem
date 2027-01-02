import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, canAll, getProfile } from "@/lib/auth";
import type { PortalList } from "@/lib/scheduling-types";
import { PortalScreen } from "./portal-screen";

export const metadata: Metadata = { title: "Portal tracking" };

async function PortalContent() {
  const profile = await getProfile();
  if (!canAll(profile, PERMISSIONS.readPortal)) {
    return <NoAccess />;
  }
  const list = await authedApi<PortalList>("/portal");
  return list.ok ? <PortalScreen list={list.data} /> : <Note kind="bad">{list.problem.detail}</Note>;
}

export default function PortalPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <PortalContent />
    </Suspense>
  );
}
