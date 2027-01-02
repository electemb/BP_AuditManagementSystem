import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, canAll, getProfile } from "@/lib/auth";
import type { ReviewList } from "@/lib/scheduling-types";
import { ReviewsScreen } from "./reviews-screen";

export const metadata: Metadata = { title: "Internal review" };

async function ReviewsContent() {
  const profile = await getProfile();
  if (!canAll(profile, PERMISSIONS.readReviews)) {
    return <NoAccess />;
  }
  const list = await authedApi<ReviewList>("/reviews");
  return list.ok ? <ReviewsScreen list={list.data} /> : <Note kind="bad">{list.problem.detail}</Note>;
}

export default function ReviewsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <ReviewsContent />
    </Suspense>
  );
}
