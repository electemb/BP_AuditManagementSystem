import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import type { RetentionList } from "@/lib/admin-types";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, canAll, getProfile } from "@/lib/auth";
import { RetentionScreen } from "./retention-screen";

export const metadata: Metadata = { title: "Retention" };

async function RetentionContent() {
  if (!canAll(await getProfile(), PERMISSIONS.manageData)) {
    return <NoAccess />;
  }

  const result = await authedApi<RetentionList>("/retention");
  return result.ok ? <RetentionScreen list={result.data} /> : <Note kind="bad">{result.problem.detail}</Note>;
}

export default function RetentionPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <RetentionContent />
    </Suspense>
  );
}
