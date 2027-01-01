import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { OutstandingRow } from "@/lib/client-types";
import { OutstandingScreen } from "./outstanding-screen";

export const metadata: Metadata = { title: "Outstanding" };

async function OutstandingContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readBilling)) {
    return <NoAccess />;
  }

  const rows = await authedApi<OutstandingRow[]>("/invoices/outstanding");
  return rows.ok ? <OutstandingScreen rows={rows.data} /> : <Note kind="bad">{rows.problem.detail}</Note>;
}

export default function OutstandingPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <OutstandingContent />
    </Suspense>
  );
}
