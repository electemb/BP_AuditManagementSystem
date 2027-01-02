import { randomUUID } from "node:crypto";
import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { CompanyListItem, Facility, Lead } from "@/lib/client-types";
import { getClientOptions } from "@/lib/clients";
import { todayIso } from "@/lib/format";
import { ApplicationWizard } from "./application-wizard";

export const metadata: Metadata = { title: "New enrollment" };

type Search = Promise<{ lead?: string; company?: string; facility?: string }>;

async function NewEnrollmentContent({ searchParams }: { searchParams: Search }) {
  const { lead: leadId, company: companyId, facility: facilityId } = await searchParams;
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.createClients)) {
    return <NoAccess />;
  }

  const [companies, facilities, options, lead] = await Promise.all([
    authedApi<CompanyListItem[]>("/companies"),
    authedApi<Facility[]>("/facilities"),
    getClientOptions(),
    leadId && can(profile, PERMISSIONS.readLeads) ? authedApi<Lead>(`/leads/${encodeURIComponent(leadId)}`) : null,
  ]);
  if (!companies.ok || !facilities.ok) {
    return <Note kind="bad">{!companies.ok ? companies.problem.detail : !facilities.ok ? facilities.problem.detail : ""}</Note>;
  }
  if (leadId && (!lead?.ok || lead.data.stage === "Converted")) {
    return <Note kind="bad">{lead?.ok ? "An enrollment has already been created from this lead." : "This lead was not found. It may have been removed."}</Note>;
  }

  // A new key on every visit, so a form left half-filled earlier never comes back with its old entries.
  return (
    <ApplicationWizard
      key={randomUUID()}
      options={options}
      companies={companies.data}
      facilities={facilities.data}
      lead={lead?.ok ? lead.data : undefined}
      companyId={companyId}
      facilityId={facilityId}
      today={todayIso()}
    />
  );
}

export default function NewEnrollmentPage(props: { searchParams: Search }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <NewEnrollmentContent {...props} />
    </Suspense>
  );
}
