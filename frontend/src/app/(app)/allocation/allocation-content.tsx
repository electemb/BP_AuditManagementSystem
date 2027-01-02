import { NoAccess, Note } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { AllocationDetail, AllocationList } from "@/lib/scheduling-types";
import { AllocationScreen } from "./allocation-screen";

/** The waiting list with one audit open: the one asked for, or the first in the list. */
export async function AllocationContent({ auditId }: { auditId?: string }) {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readOffers)) {
    return <NoAccess />;
  }

  const list = await authedApi<AllocationList>("/allocation");
  if (!list.ok) {
    return <Note kind="bad">{list.problem.detail}</Note>;
  }
  const chosen = auditId ?? list.data.items[0]?.auditId;
  if (!chosen) {
    return <AllocationScreen list={list.data} audit={null} />;
  }
  const audit = await authedApi<AllocationDetail>(`/allocation/${encodeURIComponent(chosen)}`);
  if (!audit.ok) {
    return <Note kind="bad">{audit.problem.detail}</Note>;
  }
  return <AllocationScreen list={list.data} audit={audit.data} />;
}
