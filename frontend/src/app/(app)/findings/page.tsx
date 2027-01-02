import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, canAll, getProfile } from "@/lib/auth";
import type { FindingList } from "@/lib/scheduling-types";
import { FindingsScreen } from "./findings-screen";

export const metadata: Metadata = { title: "Findings" };

async function FindingsContent() {
  const profile = await getProfile();
  if (!canAll(profile, PERMISSIONS.readPortal)) {
    return <NoAccess />;
  }
  const list = await authedApi<FindingList>("/findings");
  return list.ok ? <FindingsScreen list={list.data} /> : <Note kind="bad">{list.problem.detail}</Note>;
}

export default function FindingsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <FindingsContent />
    </Suspense>
  );
}
