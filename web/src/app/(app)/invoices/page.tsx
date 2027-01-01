import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { InvoiceList, PaymentOptions } from "@/lib/client-types";
import { InvoicesScreen } from "./invoices-screen";

export const metadata: Metadata = { title: "Tax invoices" };

async function InvoicesContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readBilling)) {
    return <NoAccess />;
  }

  const [list, options] = await Promise.all([
    authedApi<InvoiceList>("/invoices"),
    can(profile, PERMISSIONS.createBilling) ? authedApi<PaymentOptions>("/payments/options") : null,
  ]);
  return list.ok ? <InvoicesScreen list={list.data} options={options?.ok ? options.data : null} /> : <Note kind="bad">{list.problem.detail}</Note>;
}

export default function InvoicesPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <InvoicesContent />
    </Suspense>
  );
}
