import { randomUUID } from "node:crypto";
import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { AuditorOptions } from "@/lib/auditor-types";
import { AuditorForm } from "../auditor-form";

export const metadata: Metadata = { title: "Add auditor" };

async function NewAuditorContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.createPool)) {
    return <NoAccess />;
  }

  const options = await authedApi<AuditorOptions>("/auditors/options");
  // A new key on every visit, so a form left half-filled earlier never comes back with its old entries.
  return options.ok ? <AuditorForm key={randomUUID()} options={options.data} /> : <Note kind="bad">{options.problem.detail}</Note>;
}

export default function NewAuditorPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <NewAuditorContent />
    </Suspense>
  );
}
