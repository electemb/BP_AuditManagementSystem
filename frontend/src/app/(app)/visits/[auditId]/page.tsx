import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, canAll, getProfile } from "@/lib/auth";
import type { AuditFindings, AuditPortal, AuditReview, AuditVisit, MyExpenses } from "@/lib/scheduling-types";
import { AuditVisitScreen } from "./audit-visit-screen";

export const metadata: Metadata = { title: "Visit" };

/** An auditor opens their own audit here, and the API hides the rest. The office has the visit on the page of the audit. */
async function VisitContent({ params }: { params: Promise<{ auditId: string }> }) {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readVisits)) {
    return <NoAccess />;
  }

  const { auditId } = await params;
  if (canAll(profile, PERMISSIONS.readVisits) && canAll(profile, PERMISSIONS.readScheduling)) {
    redirect(`/audits/${encodeURIComponent(auditId)}?tab=visit`);
  }
  const [audit, portal, findings, review] = await Promise.all([
    authedApi<AuditVisit>(`/visits/${encodeURIComponent(auditId)}`),
    can(profile, PERMISSIONS.readPortal) ? authedApi<AuditPortal>(`/portal/${encodeURIComponent(auditId)}`) : null,
    can(profile, PERMISSIONS.readPortal) ? authedApi<AuditFindings>(`/findings/audits/${encodeURIComponent(auditId)}`) : null,
    can(profile, PERMISSIONS.readReviews) ? authedApi<AuditReview>(`/reviews/${encodeURIComponent(auditId)}`) : null,
  ]);
  if (!audit.ok) {
    return <Note kind="bad">{audit.problem.detail}</Note>;
  }

  // The auditor's claim form offers the audits they have arrived at.
  const claims = audit.data.can.addExpense ? await authedApi<MyExpenses>("/my-work/expenses") : null;
  return (
    <AuditVisitScreen
      audit={audit.data}
      portal={portal?.ok ? portal.data : null}
      findings={findings?.ok && findings.data.released ? findings.data : null}
      review={review?.ok ? review.data : null}
      claimAudits={claims?.ok ? claims.data.audits : []}
    />
  );
}

export default function VisitPage({ params }: { params: Promise<{ auditId: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <VisitContent params={params} />
    </Suspense>
  );
}
