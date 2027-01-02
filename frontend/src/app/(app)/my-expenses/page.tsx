import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { getProfile, isAuditor } from "@/lib/auth";
import type { MyExpenses } from "@/lib/scheduling-types";
import { MyExpensesScreen } from "./expenses-screen";

export const metadata: Metadata = { title: "Expenses" };

async function MyExpensesContent() {
  const profile = await getProfile();
  if (!isAuditor(profile)) {
    return <NoAccess />;
  }

  const claims = await authedApi<MyExpenses>("/my-work/expenses");
  return claims.ok ? <MyExpensesScreen claims={claims.data} paidFees={profile.userType === "Auditor"} /> : <Note kind="bad">{claims.problem.detail}</Note>;
}

export default function MyExpensesPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <MyExpensesContent />
    </Suspense>
  );
}
