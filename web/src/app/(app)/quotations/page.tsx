import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { QuotationListItem } from "@/lib/client-types";
import { QuotationsScreen } from "./quotations-screen";

export const metadata: Metadata = { title: "Quotations" };

async function QuotationsContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readQuotations)) {
    return <NoAccess />;
  }

  const quotations = await authedApi<QuotationListItem[]>("/quotations");
  if (!quotations.ok) {
    return <Note kind="bad">{quotations.problem.detail}</Note>;
  }

  return (
    <QuotationsScreen
      quotations={quotations.data}
      rights={{
        create: can(profile, PERMISSIONS.createQuotations),
        update: can(profile, PERMISSIONS.updateQuotations),
        remove: can(profile, PERMISSIONS.deleteQuotations),
      }}
    />
  );
}

export default function QuotationsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <QuotationsContent />
    </Suspense>
  );
}
