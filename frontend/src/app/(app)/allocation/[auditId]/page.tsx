import type { Metadata } from "next";
import { Suspense } from "react";
import { PageSkeleton } from "@/components/ui";
import { AllocationContent } from "../allocation-content";

export const metadata: Metadata = { title: "Allocation" };

async function Content({ params }: { params: Promise<{ auditId: string }> }) {
  const { auditId } = await params;
  return <AllocationContent auditId={auditId} />;
}

export default function AllocationAuditPage({ params }: { params: Promise<{ auditId: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <Content params={params} />
    </Suspense>
  );
}
