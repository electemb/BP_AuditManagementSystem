import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { Lead } from "@/lib/client-types";
import { getClientOptions, leadRights } from "@/lib/clients";
import { LeadsScreen } from "./leads-screen";

export const metadata: Metadata = { title: "Leads" };

async function LeadsContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readLeads)) {
    return <NoAccess />;
  }

  const [leads, options] = await Promise.all([authedApi<Lead[]>("/leads"), getClientOptions()]);
  if (!leads.ok) {
    return <Note kind="bad">{leads.problem.detail}</Note>;
  }

  return <LeadsScreen leads={leads.data} options={options} rights={leadRights(profile)} />;
}

export default function LeadsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <LeadsContent />
    </Suspense>
  );
}
