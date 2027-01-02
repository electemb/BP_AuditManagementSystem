import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, canAll, getProfile } from "@/lib/auth";
import type { MarginLine, PayableList } from "@/lib/scheduling-types";
import { PayablesScreen } from "./payables-screen";

export const metadata: Metadata = { title: "Auditor payables" };

async function PayablesContent() {
  const profile = await getProfile();
  if (!canAll(profile, PERMISSIONS.readPayables)) {
    return <NoAccess />;
  }

  const list = await authedApi<PayableList>("/payables");
  if (!list.ok) return <Note kind="bad">{list.problem.detail}</Note>;

  const margins = list.data.can.margin ? await authedApi<{ items: MarginLine[] }>("/payables/margin") : null;
  return <PayablesScreen list={list.data} margins={margins?.ok ? margins.data.items : null} canOpenAudits={canAll(profile, PERMISSIONS.readScheduling)} />;
}

export default function PayablesPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <PayablesContent />
    </Suspense>
  );
}
