import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { AuditVisit, MyExpenses } from "@/lib/scheduling-types";
import { AuditVisitScreen } from "./audit-visit-screen";

export const metadata: Metadata = { title: "Visit" };

/** The office opens any audit here. An auditor opens their own, and the API hides the rest. */
async function VisitContent({ params }: { params: Promise<{ auditId: string }> }) {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readVisits)) {
    return <NoAccess />;
  }

  const { auditId } = await params;
  const audit = await authedApi<AuditVisit>(`/visits/${encodeURIComponent(auditId)}`);
  if (!audit.ok) {
    return <Note kind="bad">{audit.problem.detail}</Note>;
  }

  // The auditor's claim form offers the audits they have arrived at.
  const claims = audit.data.can.addExpense ? await authedApi<MyExpenses>("/my-work/expenses") : null;
  return <AuditVisitScreen audit={audit.data} claimAudits={claims?.ok ? claims.data.audits : []} />;
}

export default function VisitPage({ params }: { params: Promise<{ auditId: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <VisitContent params={params} />
    </Suspense>
  );
}
