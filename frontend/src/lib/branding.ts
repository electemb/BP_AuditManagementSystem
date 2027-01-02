import "server-only";
import { cacheLife, cacheTag } from "next/cache";
import { API_BASE_URL, API_PREFIX } from "@/lib/cookies";

/** The name and logo the application goes by, set by an Admin in the organisation settings. */
export type Branding = { appName: string; organisationName: string; logoId: string | null };

export const BRANDING_TAG = "branding";

const DEFAULT: Branding = { appName: "Audit CRM", organisationName: "Blue Planet Assurance", logoId: null };

/**
 * Read by every page, signed in or not, so it is cached and refreshed when the settings are
 * saved. When the API cannot be reached the built-in name and logo are used.
 */
export async function getBranding(): Promise<Branding> {
  "use cache";
  cacheTag(BRANDING_TAG);
  cacheLife("minutes");
  try {
    const response = await fetch(`${API_BASE_URL}${API_PREFIX}/public/branding`, { headers: { Accept: "application/json" } });
    return response.ok ? ((await response.json()) as Branding) : DEFAULT;
  } catch {
    return DEFAULT;
  }
}

/** The organisation's own logo when one was uploaded, otherwise the built-in mark. */
export const logoSrc = (branding: Branding) => (branding.logoId ? `/branding/logo?v=${branding.logoId}` : "/mark.svg");
