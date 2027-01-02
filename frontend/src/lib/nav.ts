import type { Profile } from "./types";

// The main menu, in the order of the approved design. An entry shows when the signed-in
// user holds any of its permissions; the API enforces the same permissions on every call.
// Auditors hold permissions for their own records only. They get a menu of their own, so this one counts only what is held for everything.

export type NavItem = { href: string; label: string; icon: string; anyOf?: string[]; built?: boolean };
export type NavGroup = { title: string; items: NavItem[] };

const READ = {
  leads: ["leads.read"],
  enroll: ["enrollment.read"],
  research: ["research.read", "research.result.read"],
  quote: ["quotation.read"],
  billing: ["billing.read"],
  pool: ["auditor_pool.read"],
  sched: ["scheduling.read"],
  offers: ["offers.read"],
  visit: ["visits.read", "expenses.read"],
  portal: ["portal.read"],
  review: ["review.read"],
  payables: ["payables.read"],
  schemes: ["schemes.read"],
  users: ["admin.users.read"],
  roles: ["admin.roles.read"],
  settings: ["admin.settings.read"],
  data: ["admin.data_requests.manage"],
  log: ["audit_log.read"],
};

export const NAV: NavGroup[] = [
  {
    title: "",
    items: [
      { href: "/dashboard", label: "Dashboard", icon: "layout-dashboard", built: true },
      { href: "/calendar", label: "Calendar", icon: "calendar-days", anyOf: READ.sched, built: true },
    ],
  },
  {
    title: "Clients",
    items: [
      { href: "/leads", label: "Leads", icon: "target", anyOf: READ.leads, built: true },
      { href: "/follow-ups", label: "Follow-ups", icon: "phone-call", anyOf: READ.leads, built: true },
      { href: "/companies", label: "Companies", icon: "building-2", anyOf: READ.enroll, built: true },
      { href: "/facilities", label: "Facilities", icon: "factory", anyOf: READ.enroll, built: true },
      { href: "/enrollments", label: "Enrollments", icon: "file-pen-line", anyOf: READ.enroll, built: true },
      { href: "/research", label: "Client research", icon: "search-check", anyOf: READ.research, built: true },
    ],
  },
  {
    title: "Commercial",
    items: [
      { href: "/quotations", label: "Quotations", icon: "file-text", anyOf: READ.quote, built: true },
      { href: "/agreements", label: "Agreements", icon: "file-signature", anyOf: READ.quote, built: true },
      { href: "/proformas", label: "Proforma invoices", icon: "receipt", anyOf: READ.billing, built: true },
      { href: "/payments", label: "Payments received", icon: "indian-rupee", anyOf: READ.billing, built: true },
      { href: "/invoices", label: "Tax invoices", icon: "receipt-indian-rupee", anyOf: READ.billing, built: true },
      { href: "/ageing", label: "Outstanding", icon: "hourglass", anyOf: READ.billing, built: true },
    ],
  },
  {
    title: "Audits",
    items: [
      { href: "/allocation", label: "Allocation", icon: "user-search", anyOf: READ.offers, built: true },
      { href: "/offers", label: "Offers", icon: "send", anyOf: READ.offers, built: true },
      { href: "/audits", label: "All audits", icon: "clipboard-list", anyOf: READ.sched, built: true },
      { href: "/visits", label: "Visits and expenses", icon: "map-pin", anyOf: READ.visit, built: true },
      { href: "/portal", label: "Portal tracking", icon: "monitor-check", anyOf: READ.portal, built: true },
      { href: "/reviews", label: "Internal review", icon: "clipboard-check", anyOf: READ.review, built: true },
      { href: "/findings", label: "Findings", icon: "flag", anyOf: READ.portal, built: true },
    ],
  },
  {
    title: "Auditors",
    items: [
      { href: "/auditors", label: "Auditor pool", icon: "users", anyOf: READ.pool, built: true },
      { href: "/audit-firms", label: "Audit firms", icon: "briefcase", anyOf: READ.pool, built: true },
      { href: "/code-of-conduct", label: "Code of conduct", icon: "scroll-text", anyOf: READ.pool, built: true },
      { href: "/payables", label: "Auditor payables", icon: "wallet", anyOf: READ.payables, built: true },
    ],
  },
  { title: "Insight", items: [{ href: "/reports", label: "Reports", icon: "chart-column", built: true }] },
  {
    title: "Administration",
    items: [
      { href: "/users", label: "Users", icon: "user-cog", anyOf: READ.users, built: true },
      { href: "/roles", label: "Roles and permissions", icon: "shield-check", anyOf: READ.roles, built: true },
      { href: "/schemes", label: "Schemes and portals", icon: "layers", anyOf: READ.schemes, built: true },
      { href: "/rate-cards", label: "Rate cards", icon: "badge-indian-rupee", anyOf: READ.settings, built: true },
      { href: "/templates", label: "Message templates", icon: "mail", anyOf: READ.settings, built: true },
      { href: "/consent", label: "Consent register", icon: "user-check", anyOf: READ.data, built: true },
      { href: "/data-requests", label: "Data requests", icon: "inbox", anyOf: READ.data, built: true },
      { href: "/retention", label: "Retention", icon: "archive", anyOf: READ.data, built: true },
      { href: "/audit-log", label: "Audit log", icon: "scroll-text", anyOf: READ.log, built: true },
      { href: "/org-settings", label: "Organisation settings", icon: "sliders-horizontal", anyOf: READ.settings, built: true },
    ],
  },
];

/** The menu as this user sees it: entries they may open, and no empty groups. */
export function navFor(profile: Profile): NavGroup[] {
  return NAV.map((group) => ({
    title: group.title,
    items: group.items.filter((item) => {
      if (!item.anyOf) return true;
      return item.anyOf.some((permission) => profile.permissions[permission] === "All");
    }),
  })).filter((group) => group.items.length > 0);
}

export function findNavItem(path: string): NavItem | undefined {
  return NAV.flatMap((group) => group.items).find((item) => item.href === path);
}
