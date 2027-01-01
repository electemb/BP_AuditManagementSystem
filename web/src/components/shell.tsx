"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import type { NavGroup } from "@/lib/nav";
import { Menu, Popover, type MenuItem } from "./overlay";
import { Avatar, Empty, Icon } from "./ui";

// The interactive parts of the application frame: the menu, the page search, notifications
// and the account menu.

function closeNav() {
  document.body.classList.remove("nav-open");
}

export function NavLinks({ groups }: { groups: NavGroup[] }) {
  const pathname = usePathname();

  // The slide-in menu on a phone closes once a page is chosen.
  useEffect(closeNav, [pathname]);

  return (
    <nav className="nav" aria-label="Main">
      {groups.map((group) => (
        <div key={group.title}>
          {group.title ? <h4>{group.title}</h4> : null}
          {group.items.map((item) => (
            <Link
              key={item.href}
              href={item.href}
              aria-current={pathname === item.href || pathname.startsWith(`${item.href}/`) ? "page" : undefined}
            >
              <Icon name={item.icon} />
              <span>{item.label}</span>
            </Link>
          ))}
        </div>
      ))}
    </nav>
  );
}

export function MenuButton() {
  return (
    <button type="button" className="ib menu-btn" aria-label="Open menu" onClick={() => document.body.classList.add("nav-open")}>
      <Icon name="menu" />
    </button>
  );
}

export function Scrim() {
  return <div className="scrim" onClick={closeNav} />;
}

/** Search across the pages the user can open. Records join it as each module is built. */
export function PageSearch({ groups }: { groups: NavGroup[] }) {
  const [open, setOpen] = useState(false);
  const [query, setQuery] = useState("");
  const [index, setIndex] = useState(0);
  const router = useRouter();

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "k") {
        event.preventDefault();
        setOpen(true);
      }
    };
    document.addEventListener("keydown", onKey);
    return () => document.removeEventListener("keydown", onKey);
  }, []);

  const all = useMemo(
    () => groups.flatMap((group) => group.items.map((item) => ({ ...item, group: group.title || "Overview" }))),
    [groups],
  );
  const words = query.toLowerCase().split(/\s+/).filter(Boolean);
  const results = all
    .filter((item) => words.every((word) => `${item.label} ${item.group}`.toLowerCase().includes(word)))
    .slice(0, words.length ? 14 : 8);

  const close = useCallback(() => {
    setOpen(false);
    setQuery("");
    setIndex(0);
  }, []);

  function go(href: string) {
    close();
    router.push(href);
  }

  return (
    <div className="gsearch">
      <button type="button" onClick={() => setOpen(true)}>
        <Icon name="search" />
        <span>Search clients, audits, invoices</span>
        <kbd>Ctrl K</kbd>
      </button>
      {open ? (
        <CommandBox onClose={close}>
          <input
            className="in"
            placeholder="Search clients, audits, invoices, pages"
            aria-label="Search everything"
            autoComplete="off"
            autoFocus
            value={query}
            onChange={(event) => {
              setQuery(event.target.value);
              setIndex(0);
            }}
            onKeyDown={(event) => {
              if (event.key === "ArrowDown") setIndex(Math.min(results.length - 1, index + 1));
              else if (event.key === "ArrowUp") setIndex(Math.max(0, index - 1));
              else if (event.key === "Enter" && results[index]) go(results[index].href);
              else return;
              event.preventDefault();
            }}
          />
          <div className="mn">
            {results.length ? (
              <>
                <h4>Pages</h4>
                {results.map((item, i) => (
                  <a
                    key={item.href}
                    href={item.href}
                    className={i === index ? "act" : ""}
                    onClick={(event) => {
                      event.preventDefault();
                      go(item.href);
                    }}
                  >
                    <Icon name={item.icon} />
                    <span>
                      {item.label}
                      <small>{item.group}</small>
                    </span>
                  </a>
                ))}
              </>
            ) : (
              <Empty icon="search-x" title="Nothing found" description="Try a client name or a record number." />
            )}
          </div>
        </CommandBox>
      ) : null}
    </div>
  );
}

function CommandBox({ onClose, children }: { onClose: () => void; children: React.ReactNode }) {
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") onClose();
    };
    document.addEventListener("keydown", onKey);
    return () => document.removeEventListener("keydown", onKey);
  }, [onClose]);

  return (
    <div
      className="ov"
      onMouseDown={(event) => {
        if (event.target === event.currentTarget) onClose();
      }}
    >
      <div className="md cmd" role="dialog" aria-modal="true" aria-label="Search">
        {children}
      </div>
    </div>
  );
}

export function Notifications() {
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);
  const close = useCallback(() => setAnchor(null), []);

  return (
    <>
      <button type="button" className="ib" aria-label="Notifications, 0 unread" onClick={(event) => setAnchor(anchor ? null : event.currentTarget)}>
        <Icon name="bell" />
      </button>
      {anchor ? (
        <Popover anchor={anchor} right onClose={close}>
          <div style={{ width: "min(370px, calc(100vw - 16px))" }}>
            <div className="row" style={{ padding: "12px 16px", borderBottom: "1px solid var(--line)" }}>
              <h2 className="sp">Notifications</h2>
            </div>
            <Empty icon="bell" title="You are up to date" description="New notifications appear here." />
          </div>
        </Popover>
      ) : null}
    </>
  );
}

export function AccountMenu({
  name,
  role,
  signOut,
  profileHref = "/account",
}: {
  name: string;
  role: string;
  signOut: () => Promise<void>;
  /** Where "My profile and security" leads. Auditors have a profile page of their own. */
  profileHref?: string;
}) {
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);
  const [dark, setDark] = useState(false);
  const [leaving, setLeaving] = useState(false);
  const router = useRouter();
  const button = useRef<HTMLButtonElement>(null);
  const close = useCallback(() => setAnchor(null), []);

  function open() {
    setDark(document.documentElement.dataset.theme === "dark");
    setAnchor(anchor ? null : button.current);
  }

  function toggleTheme() {
    const next = dark ? "light" : "dark";
    document.documentElement.dataset.theme = next;
    try {
      localStorage.setItem("acrm-theme", next);
    } catch {
      // Private browsing: the theme simply lasts for this visit.
    }
  }

  const items: MenuItem[] = [
    { label: "My profile and security", icon: "user", onSelect: () => router.push(profileHref) },
    { label: dark ? "Light theme" : "Dark theme", icon: dark ? "sun" : "moon", onSelect: toggleTheme },
    "-",
    { label: "Sign out", icon: "log-out", onSelect: () => setLeaving(true) },
  ];

  return (
    <>
      <button ref={button} type="button" className="me" aria-label="Account menu" aria-haspopup="menu" onClick={open}>
        <Avatar name={name} />
        <div>
          <b>{name}</b>
          <small>{role}</small>
        </div>
        <Icon name="chevron-down" className="s" />
      </button>
      {anchor ? <Menu anchor={anchor} items={items} onClose={close} /> : null}
      {leaving ? <SignOut action={signOut} /> : null}
    </>
  );
}

/** Submits the sign-out action as a form post, so it works the same as any other action. */
function SignOut({ action }: { action: () => Promise<void> }) {
  const form = useRef<HTMLFormElement>(null);
  useEffect(() => form.current?.requestSubmit(), []);
  return <form ref={form} action={action} hidden />;
}

