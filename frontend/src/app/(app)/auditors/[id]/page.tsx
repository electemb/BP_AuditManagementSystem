import type { Metadata } from "next";
import { Suspense } from "react";
import { Empty, LinkButton, NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { Auditor, AuditorOptions } from "@/lib/auditor-types";
import { AuditorScreen } from "./auditor-screen";

export const metadata: Metadata = { title: "Auditor" };

async function AuditorContent({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readPool)) {
    return <NoAccess />;
  }

  const [auditor, options] = await Promise.all([authedApi<Auditor>(`/auditors/${encodeURIComponent(id)}`), authedApi<AuditorOptions>("/auditors/options")]);
  if (!auditor.ok) {
    return auditor.problem.status === 404 || auditor.problem.status === 400 ? (
      <div className="pn">
        <Empty icon="file-question" title="This auditor was not found" description="The link may be old.">
          <LinkButton href="/auditors">Back to the pool</LinkButton>
        </Empty>
      </div>
    ) : (
      <Note kind="bad">{auditor.problem.detail}</Note>
    );
  }
  if (!options.ok) {
    return <Note kind="bad">{options.problem.detail}</Note>;
  }

  return <AuditorScreen auditor={auditor.data} options={options.data} />;
}

export default function AuditorPage(props: { params: Promise<{ id: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AuditorContent {...props} />
    </Suspense>
  );
}
