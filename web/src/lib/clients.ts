import "server-only";
import { cache } from "react";
import { authedApi } from "./api";
import { PERMISSIONS, can } from "./auth";
import type { ClientOptions, ClientRights } from "./client-types";
import type { Profile } from "./types";

/** The choices the lead, company and facility forms offer. Read once per request. */
export const getClientOptions = cache(async (): Promise<ClientOptions> => {
  const result = await authedApi<ClientOptions>("/clients/options");
  if (!result.ok) {
    throw new Error(result.problem.detail);
  }
  return result.data;
});

export function leadRights(profile: Profile): ClientRights {
  return {
    create: can(profile, PERMISSIONS.createLeads),
    update: can(profile, PERMISSIONS.updateLeads),
    remove: can(profile, PERMISSIONS.deleteLeads),
    verifyKyc: false,
    enroll: can(profile, PERMISSIONS.createClients),
    startResearch: can(profile, PERMISSIONS.startResearch),
    quote: can(profile, PERMISSIONS.createQuotations),
    userId: profile.id,
  };
}

export function clientRights(profile: Profile): ClientRights {
  return {
    create: can(profile, PERMISSIONS.createClients),
    update: can(profile, PERMISSIONS.updateClients),
    remove: can(profile, PERMISSIONS.deleteClients),
    verifyKyc: can(profile, PERMISSIONS.verifyKyc),
    enroll: can(profile, PERMISSIONS.createClients),
    startResearch: can(profile, PERMISSIONS.startResearch),
    quote: can(profile, PERMISSIONS.createQuotations),
    userId: profile.id,
  };
}
