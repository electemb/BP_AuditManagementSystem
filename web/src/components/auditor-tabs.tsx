"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { Icon } from "@/components/ui";

export type AuditorTab = { href: string; label: string; icon: string; count?: number; also?: string[] };

/** The auditor's main menu: a row of tabs on a desktop, a bar along the bottom on a phone. */
export function AuditorTabs({ tabs }: { tabs: AuditorTab[] }) {
  const path = usePathname();
  const under = (prefix: string) => path === prefix || path.startsWith(`${prefix}/`);
  return (
    <nav className="atabs" aria-label="Main">
      {tabs.map((tab) => (
        <Link key={tab.href} href={tab.href} aria-current={under(tab.href) || tab.also?.some(under) ? "page" : undefined}>
          <Icon name={tab.icon} />
          <span>{tab.label}</span>
          {tab.count ? <span className="n">{tab.count}</span> : null}
        </Link>
      ))}
    </nav>
  );
}
