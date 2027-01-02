import { randomUUID } from "node:crypto";
import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { QuotationOptions } from "@/lib/client-types";
import { QuotationForm } from "../quotation-form";

export const metadata: Metadata = { title: "New quotation" };

type Search = Promise<{ enrollment?: string }>;

async function NewQuotationContent({ searchParams }: { searchParams: Search }) {
  const { enrollment } = await searchParams;
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.createQuotations)) {
    return <NoAccess />;
  }

  const options = await authedApi<QuotationOptions>("/quotations/options");
  if (!options.ok) {
    return <Note kind="bad">{options.problem.detail}</Note>;
  }

  // A new key on every visit, so a form left half-filled earlier never comes back with its old entries.
  return <QuotationForm key={randomUUID()} options={options.data} enrollmentId={enrollment} />;
}

export default function NewQuotationPage(props: { searchParams: Search }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <NewQuotationContent {...props} />
    </Suspense>
  );
}
