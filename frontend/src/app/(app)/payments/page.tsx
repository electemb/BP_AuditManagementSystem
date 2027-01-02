import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { PaymentList, PaymentOptions } from "@/lib/client-types";
import { PaymentsScreen } from "./payments-screen";

export const metadata: Metadata = { title: "Payments received" };

async function PaymentsContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readBilling)) {
    return <NoAccess />;
  }

  const [list, options] = await Promise.all([
    authedApi<PaymentList>("/payments"),
    can(profile, PERMISSIONS.createBilling) ? authedApi<PaymentOptions>("/payments/options") : null,
  ]);
  return list.ok ? <PaymentsScreen list={list.data} options={options?.ok ? options.data : null} /> : <Note kind="bad">{list.problem.detail}</Note>;
}

export default function PaymentsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <PaymentsContent />
    </Suspense>
  );
}
