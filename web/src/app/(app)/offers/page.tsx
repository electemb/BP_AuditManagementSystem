import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { OfferList } from "@/lib/scheduling-types";
import { OffersScreen } from "./offers-screen";

export const metadata: Metadata = { title: "Offers" };

async function OffersContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readOffers)) {
    return <NoAccess />;
  }
  const list = await authedApi<OfferList>("/offers");
  return list.ok ? <OffersScreen list={list.data} /> : <Note kind="bad">{list.problem.detail}</Note>;
}

export default function OffersPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <OffersContent />
    </Suspense>
  );
}
