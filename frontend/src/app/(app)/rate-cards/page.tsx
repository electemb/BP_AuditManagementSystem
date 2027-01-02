import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { RateCard } from "@/lib/client-types";
import { getClientOptions } from "@/lib/clients";
import { todayIso } from "@/lib/format";
import { RateCardsScreen } from "./rate-cards-screen";

export const metadata: Metadata = { title: "Rate cards" };

async function RateCardsContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readSettings)) {
    return <NoAccess />;
  }

  const [cards, options] = await Promise.all([authedApi<RateCard[]>("/rate-cards"), getClientOptions()]);
  if (!cards.ok) {
    return <Note kind="bad">{cards.problem.detail}</Note>;
  }

  return (
    <RateCardsScreen
      cards={cards.data}
      schemes={options.schemes.map((scheme) => ({ value: scheme.code, label: scheme.name }))}
      canEdit={can(profile, PERMISSIONS.manageSettings)}
      today={todayIso()}
    />
  );
}

export default function RateCardsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <RateCardsContent />
    </Suspense>
  );
}
