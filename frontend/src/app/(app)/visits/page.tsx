import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, canAll, getProfile } from "@/lib/auth";
import type { ExpenseList, VisitList } from "@/lib/scheduling-types";
import { VisitsScreen } from "./visits-screen";

export const metadata: Metadata = { title: "Visits and expenses" };

/** Each half shows to those who may read it: visits to Operations and reviewers, expenses to Operations and Finance. */
async function VisitsContent() {
  const profile = await getProfile();
  const seesVisits = canAll(profile, PERMISSIONS.readVisits);
  const seesExpenses = canAll(profile, PERMISSIONS.readExpenses);
  if (!seesVisits && !seesExpenses) {
    return <NoAccess />;
  }

  const [visits, expenses] = await Promise.all([
    seesVisits ? authedApi<VisitList>("/visits") : null,
    seesExpenses ? authedApi<ExpenseList>("/expenses") : null,
  ]);
  const failed = [visits, expenses].find((result) => result && !result.ok);
  if (failed && !failed.ok) {
    return <Note kind="bad">{failed.problem.detail}</Note>;
  }

  return <VisitsScreen visits={visits?.ok ? visits.data : null} expenses={expenses?.ok ? expenses.data : null} />;
}

export default function VisitsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <VisitsContent />
    </Suspense>
  );
}
