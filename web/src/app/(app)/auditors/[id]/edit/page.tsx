import { randomUUID } from "node:crypto";
import type { Metadata } from "next";
import { Suspense } from "react";
import { Empty, LinkButton, NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { Auditor, AuditorOptions } from "@/lib/auditor-types";
import { AuditorForm } from "../../auditor-form";

export const metadata: Metadata = { title: "Edit auditor" };

async function EditAuditorContent({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.updatePool)) {
    return <NoAccess />;
  }

  const [auditor, options] = await Promise.all([authedApi<Auditor>(`/auditors/${encodeURIComponent(id)}`), authedApi<AuditorOptions>("/auditors/options")]);
  if (!auditor.ok || !options.ok) {
    return <Note kind="bad">{!auditor.ok ? auditor.problem.detail : !options.ok ? options.problem.detail : ""}</Note>;
  }
  if (!auditor.data.can.update) {
    return (
      <div className="pn">
        <Empty icon="lock" title="This record cannot be changed" description="The engagement has ended, or you do not have permission to edit auditors.">
          <LinkButton href={`/auditors/${auditor.data.id}`}>Back to the auditor</LinkButton>
        </Empty>
      </div>
    );
  }

  return <AuditorForm key={randomUUID()} auditor={auditor.data} options={options.data} />;
}

export default function EditAuditorPage(props: { params: Promise<{ id: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <EditAuditorContent {...props} />
    </Suspense>
  );
}
