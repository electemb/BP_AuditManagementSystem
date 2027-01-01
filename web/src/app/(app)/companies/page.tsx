import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { CompanyListItem } from "@/lib/client-types";
import { clientRights, getClientOptions } from "@/lib/clients";
import { CompaniesScreen } from "./companies-screen";

export const metadata: Metadata = { title: "Companies" };

async function CompaniesContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readClients)) {
    return <NoAccess />;
  }

  const [companies, options] = await Promise.all([authedApi<CompanyListItem[]>("/companies"), getClientOptions()]);
  if (!companies.ok) {
    return <Note kind="bad">{companies.problem.detail}</Note>;
  }

  return <CompaniesScreen companies={companies.data} options={options} rights={clientRights(profile)} />;
}

export default function CompaniesPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CompaniesContent />
    </Suspense>
  );
}
