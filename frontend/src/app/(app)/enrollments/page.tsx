import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { EnrollmentListItem } from "@/lib/client-types";
import { clientRights, getClientOptions } from "@/lib/clients";
import { EnrollmentsScreen } from "./enrollments-screen";

export const metadata: Metadata = { title: "Enrollments" };

async function EnrollmentsContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readClients)) {
    return <NoAccess />;
  }

  const [enrollments, options] = await Promise.all([authedApi<EnrollmentListItem[]>("/enrollments"), getClientOptions()]);
  if (!enrollments.ok) {
    return <Note kind="bad">{enrollments.problem.detail}</Note>;
  }

  return <EnrollmentsScreen enrollments={enrollments.data} options={options} rights={clientRights(profile)} />;
}

export default function EnrollmentsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <EnrollmentsContent />
    </Suspense>
  );
}
