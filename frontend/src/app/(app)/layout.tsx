import { Suspense } from "react";
import { AuditorTabs, type AuditorTab } from "@/components/auditor-tabs";
import { Brand } from "@/components/brand";
import { AccountMenu, MenuButton, NavLinks, Notifications, PageSearch, Scrim } from "@/components/shell";
import { authedApi } from "@/lib/api";
import { getProfile, isAuditor } from "@/lib/auth";
import { navFor } from "@/lib/nav";
import type { MyWork } from "@/lib/scheduling-types";
import type { Profile } from "@/lib/types";
import { signOut } from "../(auth)/actions";

// Staff get the office frame with the full menu. Auditors get a lighter one that works on a
// phone: their offers, their booked audits and their own profile.
export default function AppLayout({ children }: { children: React.ReactNode }) {
  return (
    <Suspense fallback={<div className="shell" aria-busy="true" />}>
      <Frame>{children}</Frame>
    </Suspense>
  );
}

async function Frame({ children }: { children: React.ReactNode }) {
  const profile = await getProfile();
  return isAuditor(profile) ? <AuditorFrame profile={profile}>{children}</AuditorFrame> : <OfficeFrame profile={profile}>{children}</OfficeFrame>;
}

const role = (profile: Profile) => profile.roles.join(", ") || profile.userType;

function OfficeFrame({ profile, children }: { profile: Profile; children: React.ReactNode }) {
  const groups = navFor(profile);
  return (
    <div className="shell">
      <aside className="side">
        <Brand href="/dashboard" />
        <NavLinks groups={groups} />
      </aside>
      <Scrim />
      <div className="main">
        <header className="tbar">
          <MenuButton />
          <PageSearch groups={groups} />
          <span className="sp" />
          <Notifications />
          <AccountMenu name={profile.fullName} role={role(profile)} signOut={signOut} />
        </header>
        <main className="content" id="main">
          {children}
        </main>
      </div>
    </div>
  );
}

const AUDITOR_TABS: AuditorTab[] = [
  { href: "/my-offers", label: "Offers", icon: "inbox" },
  { href: "/booked", label: "Booked", icon: "calendar-check", also: ["/availability", "/visits"] },
  { href: "/check-in", label: "Check in", icon: "map-pin" },
  { href: "/my-expenses", label: "Expenses", icon: "receipt", also: ["/my-payments"] },
  { href: "/my-profile", label: "My profile", icon: "user", also: ["/code-of-conduct", "/account"] },
];

function AuditorFrame({ profile, children }: { profile: Profile; children: React.ReactNode }) {
  return (
    <div className="aud">
      <header className="atop">
        <Brand href="/my-offers" />
        <Suspense fallback={<AuditorTabs tabs={AUDITOR_TABS} />}>
          <AuditorNavigation />
        </Suspense>
        <Notifications />
        <AccountMenu name={profile.fullName} role={role(profile)} signOut={signOut} profileHref="/my-profile" />
      </header>
      <main className="content" id="main">
        {children}
      </main>
    </div>
  );
}

/** The tabs, with the number of offers still waiting for an answer. */
async function AuditorNavigation() {
  const work = await authedApi<MyWork>("/my-work");
  const waiting = work.ok ? work.data.offers.filter((offer) => offer.status === "Offered").length : 0;
  return <AuditorTabs tabs={AUDITOR_TABS.map((tab) => (tab.href === "/my-offers" ? { ...tab, count: waiting } : tab))} />;
}
