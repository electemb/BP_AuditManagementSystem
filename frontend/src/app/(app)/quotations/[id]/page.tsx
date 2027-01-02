import type { Metadata } from "next";
import { Suspense } from "react";
import { Empty, LinkButton, NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { Quotation } from "@/lib/client-types";
import { todayIso } from "@/lib/format";
import { QuotationScreen } from "./quotation-screen";

export const metadata: Metadata = { title: "Quotation" };

type Props = { params: Promise<{ id: string }>; searchParams: Promise<{ send?: string }> };

async function QuotationContent({ params, searchParams }: Props) {
  const [{ id }, { send }] = await Promise.all([params, searchParams]);
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readQuotations)) {
    return <NoAccess />;
  }

  const quotation = await authedApi<Quotation>(`/quotations/${encodeURIComponent(id)}`);
  if (!quotation.ok) {
    return quotation.problem.status === 404 || quotation.problem.status === 400 ? (
      <div className="pn">
        <Empty icon="file-question" title="This quotation was not found" description="It may have been deleted, or the link is old.">
          <LinkButton href="/quotations">Back to the list</LinkButton>
        </Empty>
      </div>
    ) : (
      <Note kind="bad">{quotation.problem.detail}</Note>
    );
  }

  return <QuotationScreen quotation={quotation.data} today={todayIso()} openSend={send === "1"} />;
}

export default function QuotationPage(props: Props) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <QuotationContent {...props} />
    </Suspense>
  );
}
