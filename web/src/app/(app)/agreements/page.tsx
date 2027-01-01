import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { AgreementListItem } from "@/lib/client-types";
import { AgreementsScreen } from "./agreements-screen";

export const metadata: Metadata = { title: "Agreements" };

async function AgreementsContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readQuotations)) {
    return <NoAccess />;
  }

  const agreements = await authedApi<AgreementListItem[]>("/agreements");
  return agreements.ok ? <AgreementsScreen agreements={agreements.data} /> : <Note kind="bad">{agreements.problem.detail}</Note>;
}

export default function AgreementsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AgreementsContent />
    </Suspense>
  );
}
