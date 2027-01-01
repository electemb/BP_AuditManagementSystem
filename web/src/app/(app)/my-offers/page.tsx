import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { getProfile, isAuditor } from "@/lib/auth";
import type { MyWork } from "@/lib/scheduling-types";
import { MyOffersScreen } from "./offers-screen";

export const metadata: Metadata = { title: "Offers" };

async function MyOffersContent() {
  if (!isAuditor(await getProfile())) {
    return <NoAccess />;
  }

  const work = await authedApi<MyWork>("/my-work");
  return work.ok ? <MyOffersScreen work={work.data} /> : <Note kind="bad">{work.problem.detail}</Note>;
}

export default function MyOffersPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <MyOffersContent />
    </Suspense>
  );
}
