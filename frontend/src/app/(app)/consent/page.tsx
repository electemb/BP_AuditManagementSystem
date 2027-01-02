import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import type { ConsentLine } from "@/lib/admin-types";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, canAll, getProfile } from "@/lib/auth";
import { ConsentScreen } from "./consent-screen";

export const metadata: Metadata = { title: "Consent register" };

async function ConsentContent() {
  if (!canAll(await getProfile(), PERMISSIONS.manageData)) {
    return <NoAccess />;
  }

  const result = await authedApi<ConsentLine[]>("/consents");
  return result.ok ? <ConsentScreen items={result.data} /> : <Note kind="bad">{result.problem.detail}</Note>;
}

export default function ConsentPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <ConsentContent />
    </Suspense>
  );
}
