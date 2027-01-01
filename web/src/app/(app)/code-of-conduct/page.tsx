import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { Conduct } from "@/lib/auditor-types";
import { ConductScreen } from "./conduct-screen";

export const metadata: Metadata = { title: "Code of conduct" };

async function ConductContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readPool)) {
    return <NoAccess />;
  }

  const conduct = await authedApi<Conduct>("/code-of-conduct");
  return conduct.ok ? <ConductScreen conduct={conduct.data} /> : <Note kind="bad">{conduct.problem.detail}</Note>;
}

export default function ConductPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <ConductContent />
    </Suspense>
  );
}
