import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import type { DataRequestList } from "@/lib/admin-types";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, canAll, getProfile } from "@/lib/auth";
import { RequestsScreen } from "./requests-screen";

export const metadata: Metadata = { title: "Data requests" };

async function DataRequestsContent() {
  if (!canAll(await getProfile(), PERMISSIONS.manageData)) {
    return <NoAccess />;
  }

  const result = await authedApi<DataRequestList>("/data-requests");
  return result.ok ? <RequestsScreen list={result.data} /> : <Note kind="bad">{result.problem.detail}</Note>;
}

export default function DataRequestsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <DataRequestsContent />
    </Suspense>
  );
}
