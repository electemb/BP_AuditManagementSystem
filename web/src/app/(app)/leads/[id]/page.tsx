import type { Metadata } from "next";
import { Suspense } from "react";
import { Empty, LinkButton, NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { Lead } from "@/lib/client-types";
import { getClientOptions, leadRights } from "@/lib/clients";
import { LeadScreen } from "./lead-screen";

export const metadata: Metadata = { title: "Lead" };

async function LeadContent({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readLeads)) {
    return <NoAccess />;
  }

  const [lead, options] = await Promise.all([authedApi<Lead>(`/leads/${encodeURIComponent(id)}`), getClientOptions()]);
  if (!lead.ok) {
    return lead.problem.status === 404 || lead.problem.status === 400 ? (
      <div className="pn">
        <Empty icon="file-question" title="This lead was not found" description="It may have been removed, or the link is old.">
          <LinkButton href="/leads">Back to the list</LinkButton>
        </Empty>
      </div>
    ) : (
      <Note kind="bad">{lead.problem.detail}</Note>
    );
  }

  return <LeadScreen lead={lead.data} options={options} rights={leadRights(profile)} />;
}

export default function LeadPage(props: { params: Promise<{ id: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <LeadContent {...props} />
    </Suspense>
  );
}
