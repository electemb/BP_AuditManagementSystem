import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { CompanyListItem, EnrollmentListItem, Facility } from "@/lib/client-types";
import { clientRights, getClientOptions } from "@/lib/clients";
import { EnrollmentsScreen } from "./enrollments-screen";

export const metadata: Metadata = { title: "Enrollments" };

async function EnrollmentsContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readClients)) {
    return <NoAccess />;
  }

  const [enrollments, companies, facilities, options] = await Promise.all([
    authedApi<EnrollmentListItem[]>("/enrollments"),
    authedApi<CompanyListItem[]>("/companies"),
    authedApi<Facility[]>("/facilities"),
    getClientOptions(),
  ]);
  const failed = [enrollments, companies, facilities].find((result) => !result.ok);
  if (!enrollments.ok || !companies.ok || !facilities.ok) {
    return <Note kind="bad">{failed && !failed.ok ? failed.problem.detail : "The enrollments could not be read."}</Note>;
  }

  return (
    <EnrollmentsScreen
      enrollments={enrollments.data}
      options={options}
      lookups={{ companies: companies.data, facilities: facilities.data }}
      rights={clientRights(profile)}
    />
  );
}

export default function EnrollmentsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <EnrollmentsContent />
    </Suspense>
  );
}
