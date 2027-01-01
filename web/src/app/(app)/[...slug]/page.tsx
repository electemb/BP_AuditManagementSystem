import type { Metadata } from "next";
import { Empty, LinkButton, NoAccess, PageHead, PageSkeleton } from "@/components/ui";
import { getProfile } from "@/lib/auth";
import { findNavItem, navFor } from "@/lib/nav";
import { Suspense } from "react";

export const metadata: Metadata = { title: "Audit CRM" };

// Menu entries whose module is not built yet land here, so the menu already matches the
// approved design and nothing leads to a broken page.
async function PendingContent({ params }: { params: Promise<{ slug: string[] }> }) {
  const [{ slug }, profile] = await Promise.all([params, getProfile()]);
  const item = slug.length === 1 ? findNavItem(`/${slug[0]}`) : undefined;

  if (!item) {
    return (
      <div className="pn">
        <Empty icon="file-question" title="This page does not exist" description="The link may be old.">
          <LinkButton kind="p" href="/dashboard">
            Go to the start page
          </LinkButton>
        </Empty>
      </div>
    );
  }

  const allowed = navFor(profile).some((group) => group.items.some((entry) => entry.href === item.href));
  if (!allowed) {
    return <NoAccess />;
  }

  return (
    <>
      <PageHead title={item.label} />
      <div className="pn">
        <Empty icon={item.icon} title="This module is not built yet" description="Sign-in, users, roles and security are ready. This screen comes with its module." />
      </div>
    </>
  );
}

// The page reads the request (cookies or the link), so it streams in behind this boundary and
// navigation to it stays instant.
export default function PendingPage(props: { params: Promise<{ slug: string[] }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <PendingContent {...props} />
    </Suspense>
  );
}
