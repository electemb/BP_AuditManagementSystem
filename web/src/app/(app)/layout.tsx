import { Suspense } from "react";
import { Brand } from "@/components/brand";
import { AccountMenu, MenuButton, NavLinks, Notifications, PageSearch, Scrim } from "@/components/shell";
import { Skeleton } from "@/components/ui";
import { getProfile } from "@/lib/auth";
import { navFor } from "@/lib/nav";
import { signOut } from "../(auth)/actions";

// The frame (brand, bars) is the same for everyone, so it is sent at once. What depends on
// who is signed in streams in behind the Suspense boundaries;.
export default function AppLayout({ children }: { children: React.ReactNode }) {
  return (
    <div className="shell">
      <aside className="side">
        <Brand href="/dashboard" />
        <Suspense fallback={<nav className="nav" aria-label="Main" aria-busy="true" />}>
          <Navigation />
        </Suspense>
      </aside>
      <Scrim />
      <div className="main">
        <header className="tbar">
          <MenuButton />
          <Suspense fallback={<TopBarSkeleton />}>
            <TopBar />
          </Suspense>
        </header>
        <main className="content" id="main">
          {children}
        </main>
      </div>
    </div>
  );
}

async function Navigation() {
  return <NavLinks groups={navFor(await getProfile())} />;
}

async function TopBar() {
  const profile = await getProfile();
  return (
    <>
      <PageSearch groups={navFor(profile)} />
      <span className="sp" />
      <Notifications />
      <AccountMenu name={profile.fullName} role={profile.roles.join(", ") || profile.userType} signOut={signOut} />
    </>
  );
}

function TopBarSkeleton() {
  return (
    <>
      <span className="sp" />
      <Skeleton width={170} height={36} />
    </>
  );
}
