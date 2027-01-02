import "server-only";
import { cache } from "react";
import { authedApi } from "./api";
import type { Profile } from "./types";

/** The signed-in user, read once per request however many components ask for it. */
export const getProfile = cache(async (): Promise<Profile> => {
  const result = await authedApi<Profile>("/me");
  if (!result.ok) {
    throw new Error(result.problem.detail);
  }
  return result.data;
});

/**
 * Whether the user holds a permission. Use it to decide what to show; the API enforces the
 * same rule on every call, so hiding something here is never the only protection.
 */
export function can(profile: Profile, permission: string): boolean {
  return permission in profile.permissions;
}

/** Whether the user holds a permission for every record, as office staff do. Auditors hold theirs for their own records only. */
export function canAll(profile: Profile, permission: string): boolean {
  return profile.permissions[permission] === "All";
}

/**
 * Whether the user works as an auditor: full-time auditors are staff accounts and the others
 * are auditor accounts, but all of them answer offers, and only their own.
 */
export function isAuditor(profile: Profile): boolean {
  return profile.permissions["offers.respond"] === "Own";
}

export const PERMISSIONS = {
  readUsers: "admin.users.read",
  manageUsers: "admin.users.manage",
  readRoles: "admin.roles.read",
  readSettings: "admin.settings.read",
  manageSettings: "admin.settings.manage",
  readLeads: "leads.read",
  createLeads: "leads.create",
  updateLeads: "leads.update",
  readClients: "enrollment.read",
  createClients: "enrollment.create",
  updateClients: "enrollment.update",
  verifyKyc: "enrollment.kyc.verify",
  readResearch: "research.read",
  readResearchResult: "research.result.read",
  startResearch: "research.create",
  readQuotations: "quotation.read",
  createQuotations: "quotation.create",
  updateQuotations: "quotation.update",
  readBilling: "billing.read",
  createBilling: "billing.create",
  updateBilling: "billing.update",
  readOffers: "offers.read",
  readScheduling: "scheduling.read",
  viewUnmasked: "enrollment.pii.unmask",
  readVisits: "visits.read",
  readExpenses: "expenses.read",
  readPortal: "portal.read",
  readReviews: "review.read",
  readSchemes: "schemes.read",
  readPayables: "payables.read",
  manageData: "admin.data_requests.manage",
  readLog: "audit_log.read",
  readPool: "auditor_pool.read",
  createPool: "auditor_pool.create",
  updatePool: "auditor_pool.update",
} as const;

const ROLE_ORDER = ["Admin", "Sales & Marketing", "Operations", "Finance", "Reviewer", "Internal Auditor", "External Auditor", "Customer"];

/** Roles in the order the business lists them; roles an Admin adds later follow, by name. */
export function inRoleOrder<T extends { name: string }>(roles: T[]): T[] {
  const rank = (role: T) => {
    const index = ROLE_ORDER.indexOf(role.name);
    return index < 0 ? ROLE_ORDER.length : index;
  };
  return [...roles].sort((a, b) => rank(a) - rank(b) || a.name.localeCompare(b.name));
}
