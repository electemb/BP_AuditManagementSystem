import type { Metadata } from "next";
import { Suspense } from "react";
import { Empty, LinkButton, NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { PaymentOptions, Proforma } from "@/lib/client-types";
import { ProformaScreen } from "./proforma-screen";

export const metadata: Metadata = { title: "Proforma" };

async function ProformaContent({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readBilling)) {
    return <NoAccess />;
  }

  const [proforma, options] = await Promise.all([
    authedApi<Proforma>(`/proformas/${encodeURIComponent(id)}`),
    can(profile, PERMISSIONS.createBilling) ? authedApi<PaymentOptions>("/payments/options") : null,
  ]);
  if (!proforma.ok) {
    return proforma.problem.status === 404 || proforma.problem.status === 400 ? (
      <div className="pn">
        <Empty icon="file-question" title="This proforma was not found" description="The link may be old.">
          <LinkButton href="/proformas">Back to the list</LinkButton>
        </Empty>
      </div>
    ) : (
      <Note kind="bad">{proforma.problem.detail}</Note>
    );
  }

  return <ProformaScreen proforma={proforma.data} options={options?.ok ? options.data : null} />;
}

export default function ProformaPage(props: { params: Promise<{ id: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <ProformaContent {...props} />
    </Suspense>
  );
}
