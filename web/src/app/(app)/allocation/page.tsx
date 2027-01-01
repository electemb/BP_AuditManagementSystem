import type { Metadata } from "next";
import { Suspense } from "react";
import { PageSkeleton } from "@/components/ui";
import { AllocationContent } from "./allocation-content";

export const metadata: Metadata = { title: "Allocation" };

export default function AllocationPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AllocationContent />
    </Suspense>
  );
}
