import type { Metadata } from "next";
import { Suspense } from "react";
import { Empty, LinkButton, NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { Agreement } from "@/lib/client-types";
import { todayIso } from "@/lib/format";
import { AgreementScreen } from "./agreement-screen";

export const metadata: Metadata = { title: "Agreement" };

async function AgreementContent({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readQuotations)) {
    return <NoAccess />;
  }

  const agreement = await authedApi<Agreement>(`/agreements/${encodeURIComponent(id)}`);
  if (!agreement.ok) {
    return agreement.problem.status === 404 || agreement.problem.status === 400 ? (
      <div className="pn">
        <Empty icon="file-question" title="This agreement was not found" description="The link may be old.">
          <LinkButton href="/agreements">Back to the list</LinkButton>
        </Empty>
      </div>
    ) : (
      <Note kind="bad">{agreement.problem.detail}</Note>
    );
  }

  return <AgreementScreen agreement={agreement.data} today={todayIso()} />;
}

export default function AgreementPage(props: { params: Promise<{ id: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AgreementContent {...props} />
    </Suspense>
  );
}
