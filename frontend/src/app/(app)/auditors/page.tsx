import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { AuditorList, AuditorOptions } from "@/lib/auditor-types";
import { AuditorsScreen } from "./auditors-screen";

export const metadata: Metadata = { title: "Auditor pool" };

async function AuditorsContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readPool)) {
    return <NoAccess />;
  }

  const [list, options] = await Promise.all([authedApi<AuditorList>("/auditors"), authedApi<AuditorOptions>("/auditors/options")]);
  if (!list.ok || !options.ok) {
    return <Note kind="bad">{!list.ok ? list.problem.detail : !options.ok ? options.problem.detail : ""}</Note>;
  }
  return <AuditorsScreen list={list.data} options={options.data} />;
}

export default function AuditorsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AuditorsContent />
    </Suspense>
  );
}
