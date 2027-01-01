import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { Facility } from "@/lib/client-types";
import { clientRights, getClientOptions } from "@/lib/clients";
import { FacilitiesScreen } from "./facilities-screen";

export const metadata: Metadata = { title: "Facilities" };

async function FacilitiesContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readClients)) {
    return <NoAccess />;
  }

  const [facilities, options] = await Promise.all([authedApi<Facility[]>("/facilities"), getClientOptions()]);
  if (!facilities.ok) {
    return <Note kind="bad">{facilities.problem.detail}</Note>;
  }

  return <FacilitiesScreen facilities={facilities.data} options={options} rights={clientRights(profile)} />;
}

export default function FacilitiesPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <FacilitiesContent />
    </Suspense>
  );
}
