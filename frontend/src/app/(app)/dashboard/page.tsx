import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { DescriptionList, LinkButton, Note, PageHead, PageSkeleton, Panel, Pill } from "@/components/ui";
import { getProfile, isAuditor } from "@/lib/auth";
import { plural } from "@/lib/format";
import { Suspense } from "react";

export const metadata: Metadata = { title: "Dashboard" };

async function DashboardContent() {
  const profile = await getProfile();

  // Auditors start from their offers.
  if (isAuditor(profile)) {
    redirect("/my-offers");
  }

  return (
    <>
      <PageHead title="Dashboard" description={`Welcome, ${profile.fullName.split(" ")[0]}. Your work appears here as each module is built.`} />
      <div className="stack">
        {!profile.mfaEnabled ? (
          <Note icon="shield-check">
            <b>Protect your account with two-factor sign-in.</b> It stops someone who learns your password from signing in.{" "}
            <Link href="/account/two-factor">Turn it on</Link>
          </Note>
        ) : null}
        <Panel
          title="Your access"
          description="What you can see and do comes from your role."
          right={
            <LinkButton small href="/account">
              My profile and security
            </LinkButton>
          }
        >
          <DescriptionList
            items={[
              ["Signed in as", profile.email],
              ["Account type", profile.userType],
              [
                "Role",
                <span key="roles" className="row wrap">
                  {profile.roles.map((role) => (
                    <Pill key={role} tone="info">
                      {role}
                    </Pill>
                  ))}
                </span>,
              ],
              ["Permissions", plural(Object.keys(profile.permissions).length, "permission")],
            ]}
          />
        </Panel>
      </div>
    </>
  );
}

// The page reads the request (cookies or the link), so it streams in behind this boundary and
// navigation to it stays instant.
export default function DashboardPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <DashboardContent />
    </Suspense>
  );
}
