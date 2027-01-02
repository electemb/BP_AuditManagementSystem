import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { PaymentOptions, ProformaList } from "@/lib/client-types";
import { ProformasScreen } from "./proformas-screen";

export const metadata: Metadata = { title: "Proforma invoices" };

async function ProformasContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readBilling)) {
    return <NoAccess />;
  }

  const [list, options] = await Promise.all([
    authedApi<ProformaList>("/proformas"),
    can(profile, PERMISSIONS.createBilling) ? authedApi<PaymentOptions>("/payments/options") : null,
  ]);
  return list.ok ? <ProformasScreen list={list.data} options={options?.ok ? options.data : null} /> : <Note kind="bad">{list.problem.detail}</Note>;
}

export default function ProformasPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <ProformasContent />
    </Suspense>
  );
}
