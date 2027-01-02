import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import type { MessageTemplateList } from "@/lib/admin-types";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, canAll, getProfile } from "@/lib/auth";
import { TemplatesScreen } from "./templates-screen";

export const metadata: Metadata = { title: "Message templates" };

async function TemplatesContent() {
  if (!canAll(await getProfile(), PERMISSIONS.readSettings)) {
    return <NoAccess />;
  }

  const result = await authedApi<MessageTemplateList>("/message-templates");
  return result.ok ? <TemplatesScreen list={result.data} /> : <Note kind="bad">{result.problem.detail}</Note>;
}

export default function TemplatesPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <TemplatesContent />
    </Suspense>
  );
}
