import type { Metadata } from "next";
import { Suspense } from "react";
import { Empty, LinkButton, NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { ResearchFile } from "@/lib/client-types";
import { todayIso } from "@/lib/format";
import { ResearchFileScreen } from "./research-file-screen";

export const metadata: Metadata = { title: "Client research" };

async function ResearchFileContent({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readResearch)) {
    return <NoAccess />;
  }

  const file = await authedApi<ResearchFile>(`/research/${encodeURIComponent(id)}`);
  if (!file.ok) {
    if (file.problem.status === 403) {
      return <NoAccess />;
    }
    return file.problem.status === 404 || file.problem.status === 400 ? (
      <div className="pn">
        <Empty icon="file-question" title="This research file was not found" description="It may have been removed, or the link is old.">
          <LinkButton href="/research">Back to the list</LinkButton>
        </Empty>
      </div>
    ) : (
      <Note kind="bad">{file.problem.detail}</Note>
    );
  }

  return <ResearchFileScreen file={file.data} today={todayIso()} />;
}

export default function ResearchFilePage(props: { params: Promise<{ id: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <ResearchFileContent {...props} />
    </Suspense>
  );
}
