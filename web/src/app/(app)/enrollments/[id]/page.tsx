import type { Metadata } from "next";
import { Suspense } from "react";
import { Empty, LinkButton, NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { Enrollment } from "@/lib/client-types";
import { clientRights } from "@/lib/clients";
import { EnrollmentScreen } from "./enrollment-screen";

export const metadata: Metadata = { title: "Enrollment" };

async function EnrollmentContent({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readClients)) {
    return <NoAccess />;
  }

  const enrollment = await authedApi<Enrollment>(`/enrollments/${encodeURIComponent(id)}`);
  if (!enrollment.ok) {
    return enrollment.problem.status === 404 || enrollment.problem.status === 400 ? (
      <div className="pn">
        <Empty icon="file-question" title="This enrollment was not found" description="It may have been removed, or the link is old.">
          <LinkButton href="/enrollments">Back to the list</LinkButton>
        </Empty>
      </div>
    ) : (
      <Note kind="bad">{enrollment.problem.detail}</Note>
    );
  }

  return <EnrollmentScreen enrollment={enrollment.data} rights={clientRights(profile)} />;
}

export default function EnrollmentPage(props: { params: Promise<{ id: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <EnrollmentContent {...props} />
    </Suspense>
  );
}
