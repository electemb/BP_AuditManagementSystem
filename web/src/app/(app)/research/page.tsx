import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { ResearchListItem } from "@/lib/client-types";
import { ResearchScreen } from "./research-screen";

export const metadata: Metadata = { title: "Client research" };

async function ResearchContent() {
  const profile = await getProfile();
  const findings = can(profile, PERMISSIONS.readResearch);
  if (!findings && !can(profile, PERMISSIONS.readResearchResult)) {
    return <NoAccess />;
  }

  const research = await authedApi<ResearchListItem[]>("/research");
  if (!research.ok) {
    return <Note kind="bad">{research.problem.detail}</Note>;
  }

  return <ResearchScreen research={research.data} findings={findings} />;
}

export default function ResearchPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <ResearchContent />
    </Suspense>
  );
}
