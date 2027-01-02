import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { getProfile, isAuditor } from "@/lib/auth";
import type { Auditor, AuditorOptions } from "@/lib/auditor-types";
import { MyProfileScreen } from "./profile-screen";

export const metadata: Metadata = { title: "My profile" };

async function MyProfileContent() {
  if (!isAuditor(await getProfile())) {
    return <NoAccess />;
  }

  const [auditor, options] = await Promise.all([authedApi<Auditor>("/auditors/me"), authedApi<AuditorOptions>("/auditors/options")]);
  if (!auditor.ok) {
    return <Note kind="bad">{auditor.problem.detail}</Note>;
  }
  if (!options.ok) {
    return <Note kind="bad">{options.problem.detail}</Note>;
  }

  return <MyProfileScreen auditor={auditor.data} options={options.data} />;
}

export default function MyProfilePage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <MyProfileContent />
    </Suspense>
  );
}
