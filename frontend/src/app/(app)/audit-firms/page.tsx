import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { AuditFirmList } from "@/lib/auditor-types";
import { FirmsScreen } from "./firms-screen";

export const metadata: Metadata = { title: "Audit firms" };

async function FirmsContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readPool)) {
    return <NoAccess />;
  }

  const list = await authedApi<AuditFirmList>("/audit-firms");
  return list.ok ? <FirmsScreen list={list.data} /> : <Note kind="bad">{list.problem.detail}</Note>;
}

export default function AuditFirmsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <FirmsContent />
    </Suspense>
  );
}
