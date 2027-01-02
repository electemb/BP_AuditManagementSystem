import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, canAll, getProfile } from "@/lib/auth";
import type { AuditDetail, AuditFindings, AuditPortal, AuditReview, AuditVisit } from "@/lib/scheduling-types";
import { AuditScreen, type AuditTab } from "./audit-screen";

export const metadata: Metadata = { title: "Audit" };

type Props = { params: Promise<{ auditId: string }>; searchParams: Promise<{ tab?: string | string[] }> };

const TABS: AuditTab[] = ["overview", "schedule", "visit", "portal", "findings", "review", "history"];

async function AuditContent({ params, searchParams }: Props) {
  const profile = await getProfile();
  if (!canAll(profile, PERMISSIONS.readScheduling)) {
    return <NoAccess />;
  }

  const [{ auditId }, { tab }] = await Promise.all([params, searchParams]);
  const id = encodeURIComponent(auditId);
  const [audit, visit, portal, findings, review] = await Promise.all([
    authedApi<AuditDetail>(`/audits/${id}`),
    canAll(profile, PERMISSIONS.readVisits) ? authedApi<AuditVisit>(`/visits/${id}`) : null,
    // Sales are refused until the report is released.
    canAll(profile, PERMISSIONS.readPortal) ? authedApi<AuditPortal>(`/portal/${id}`) : null,
    canAll(profile, PERMISSIONS.readPortal) ? authedApi<AuditFindings>(`/findings/audits/${id}`) : null,
    canAll(profile, PERMISSIONS.readReviews) ? authedApi<AuditReview>(`/reviews/${id}`) : null,
  ]);
  if (!audit.ok) {
    return <Note kind="bad">{audit.problem.detail}</Note>;
  }
  return (
    <AuditScreen
      key={auditId}
      audit={audit.data}
      visit={visit?.ok ? visit.data : null}
      portal={portal?.ok ? portal.data : null}
      findings={findings?.ok && findings.data.released ? findings.data : null}
      review={review?.ok ? review.data : null}
      firstTab={TABS.find((known) => known === tab) ?? "overview"}
      canReveal={can(profile, PERMISSIONS.viewUnmasked)}
    />
  );
}

export default function AuditPage(props: Props) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AuditContent {...props} />
    </Suspense>
  );
}
