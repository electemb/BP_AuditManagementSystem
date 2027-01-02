import type { Metadata } from "next";
import { NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile, inRoleOrder } from "@/lib/auth";
import type { Paged, Role, UserSummary } from "@/lib/types";
import { UsersScreen } from "./users-screen";
import { Suspense } from "react";

export const metadata: Metadata = { title: "Users" };

const PAGE_SIZE = 100;

async function UsersContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readUsers)) {
    return <NoAccess />;
  }

  const canManage = can(profile, PERMISSIONS.manageUsers);
  const [users, roles] = await Promise.all([allUsers(), canManage ? authedApi<Role[]>("/admin/roles") : null]);
  if (typeof users === "string") {
    return <Note kind="bad">{users}</Note>;
  }

  return <UsersScreen users={users} roles={roles?.ok ? inRoleOrder(roles.data) : []} canManage={canManage} selfId={profile.id} />;
}

/** The list filters and counts in the browser, so it needs every user, not one page. */
async function allUsers(): Promise<UserSummary[] | string> {
  const users: UserSummary[] = [];
  for (let page = 1; ; page++) {
    const result = await authedApi<Paged<UserSummary>>(`/admin/users?page=${page}&pageSize=${PAGE_SIZE}`);
    if (!result.ok) {
      return result.problem.detail;
    }
    users.push(...result.data.items);
    if (users.length >= result.data.total || result.data.items.length === 0) {
      return users;
    }
  }
}

// The page reads the request (cookies or the link), so it streams in behind this boundary and
// navigation to it stays instant.
export default function UsersPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <UsersContent />
    </Suspense>
  );
}
