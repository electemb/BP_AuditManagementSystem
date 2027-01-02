import { randomUUID } from "node:crypto";
import type { Metadata } from "next";
import { Suspense } from "react";
import { LinkButton, NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { Quotation, QuotationOptions } from "@/lib/client-types";
import { todayIso } from "@/lib/format";
import { QuotationForm } from "../../quotation-form";

export const metadata: Metadata = { title: "Edit quotation" };

type Props = { params: Promise<{ id: string }>; searchParams: Promise<{ revision?: string }> };

async function EditQuotationContent({ params, searchParams }: Props) {
  const [{ id }, { revision }] = await Promise.all([params, searchParams]);
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.updateQuotations)) {
    return <NoAccess />;
  }

  const quotation = await authedApi<Quotation>(`/quotations/${encodeURIComponent(id)}`);
  if (!quotation.ok) {
    return <Note kind="bad">{quotation.problem.status === 404 ? "This quotation was not found. It may have been deleted." : quotation.problem.detail}</Note>;
  }

  const asRevision = revision === "1";
  const allowed = asRevision ? quotation.data.can.revise : quotation.data.can.edit;
  if (!allowed) {
    return (
      <Note kind="warn">
        {asRevision
          ? "A new revision can be made only while the quotation is with the client."
          : "This quotation has been sent. Create a new revision to change it."}
        <div style={{ marginTop: 8 }}>
          <LinkButton small href={`/quotations/${quotation.data.summary.id}`}>
            Back to the quotation
          </LinkButton>
        </div>
      </Note>
    );
  }

  // The form only needs the rules here; the enrollment is fixed once a quotation exists.
  const options: QuotationOptions = {
    enrollments: [],
    discountLimitPercent: quotation.data.discountLimitPercent,
    maxDiscountPercent: 50,
    today: todayIso(),
    defaultValidDays: 30,
  };
  // A new key on every visit, so a form left half-filled earlier never comes back with its old entries.
  return <QuotationForm key={randomUUID()} options={options} quotation={quotation.data} revision={asRevision} />;
}

export default function EditQuotationPage(props: Props) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <EditQuotationContent {...props} />
    </Suspense>
  );
}
