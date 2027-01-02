import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, canAll, getProfile } from "@/lib/auth";
import type { SchemeList } from "@/lib/scheduling-types";
import { SchemesScreen } from "./schemes-screen";

export const metadata: Metadata = { title: "Schemes and portals" };

async function SchemesContent() {
  const profile = await getProfile();
  if (!canAll(profile, PERMISSIONS.readSchemes)) {
    return <NoAccess />;
  }
  const list = await authedApi<SchemeList>("/schemes");
  return list.ok ? <SchemesScreen list={list.data} /> : <Note kind="bad">{list.problem.detail}</Note>;
}

export default function SchemesPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <SchemesContent />
    </Suspense>
  );
}
