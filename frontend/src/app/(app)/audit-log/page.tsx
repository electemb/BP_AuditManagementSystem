import type { Metadata } from "next";
import { Suspense } from "react";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import type { AuditLog } from "@/lib/admin-types";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, canAll, getProfile } from "@/lib/auth";
import { isDate, type SearchParams } from "@/lib/search";
import { LogScreen } from "./log-screen";

export const metadata: Metadata = { title: "Audit log" };

async function AuditLogContent({ searchParams }: { searchParams: SearchParams }) {
  if (!canAll(await getProfile(), PERMISSIONS.readLog)) {
    return <NoAccess />;
  }

  const { from, to } = await searchParams;
  const query = new URLSearchParams();
  if (isDate(from)) query.set("from", from);
  if (isDate(to)) query.set("to", to);
  const result = await authedApi<AuditLog>(`/audit-log?${query}`);
  return result.ok ? <LogScreen log={result.data} /> : <Note kind="bad">{result.problem.errors?.to?.[0] ?? result.problem.detail}</Note>;
}

export default function AuditLogPage({ searchParams }: { searchParams: SearchParams }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AuditLogContent searchParams={searchParams} />
    </Suspense>
  );
}
