import type { Metadata } from "next";
import { Suspense } from "react";
import { Empty, LinkButton, NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { Invoice, PaymentOptions } from "@/lib/client-types";
import { InvoiceScreen } from "./invoice-screen";

export const metadata: Metadata = { title: "Tax invoice" };

async function InvoiceContent({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readBilling)) {
    return <NoAccess />;
  }

  const [invoice, options] = await Promise.all([
    authedApi<Invoice>(`/invoices/${encodeURIComponent(id)}`),
    can(profile, PERMISSIONS.createBilling) ? authedApi<PaymentOptions>("/payments/options") : null,
  ]);
  if (!invoice.ok) {
    return invoice.problem.status === 404 || invoice.problem.status === 400 ? (
      <div className="pn">
        <Empty icon="file-question" title="This invoice was not found" description="The link may be old.">
          <LinkButton href="/invoices">Back to the list</LinkButton>
        </Empty>
      </div>
    ) : (
      <Note kind="bad">{invoice.problem.detail}</Note>
    );
  }

  return <InvoiceScreen invoice={invoice.data} options={options?.ok ? options.data : null} />;
}

export default function InvoicePage(props: { params: Promise<{ id: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <InvoiceContent {...props} />
    </Suspense>
  );
}
