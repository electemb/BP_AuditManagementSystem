import type { Metadata } from "next";
import { Suspense } from "react";
import { Empty, LinkButton, NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { Facility } from "@/lib/client-types";
import { clientRights, getClientOptions } from "@/lib/clients";
import { FacilityScreen } from "./facility-screen";

export const metadata: Metadata = { title: "Facility" };

async function FacilityContent({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readClients)) {
    return <NoAccess />;
  }

  const [facility, options] = await Promise.all([authedApi<Facility>(`/facilities/${encodeURIComponent(id)}`), getClientOptions()]);
  if (!facility.ok) {
    return facility.problem.status === 404 || facility.problem.status === 400 ? (
      <div className="pn">
        <Empty icon="file-question" title="This facility was not found" description="It may have been removed, or the link is old.">
          <LinkButton href="/facilities">Back to the list</LinkButton>
        </Empty>
      </div>
    ) : (
      <Note kind="bad">{facility.problem.detail}</Note>
    );
  }

  return <FacilityScreen facility={facility.data} options={options} rights={clientRights(profile)} />;
}

export default function FacilityPage(props: { params: Promise<{ id: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <FacilityContent {...props} />
    </Suspense>
  );
}
