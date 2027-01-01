import type { TokenPair } from "./types";

// Cookie names and options shared by the proxy and the server-side session helpers.

export const SESSION_COOKIE = "bp_session";
export const MFA_COOKIE = "bp_mfa";
export const DEVICE_COOKIE = "bp_device";
export const RECOVERY_CODES_COOKIE = "bp_recovery_codes";

export const API_BASE_URL = process.env.API_BASE_URL ?? "http://localhost:5080";
export const API_PREFIX = "/api/v1";
export const HOME_PATH = "/dashboard";
export const SIGN_IN_PATH = "/sign-in";

export type Session = TokenPair;

export function cookieOptions(expires: Date) {
  return {
    httpOnly: true,
    secure: process.env.NODE_ENV === "production",
    sameSite: "lax" as const,
    path: "/",
    expires,
  };
}

/** Accepts only paths inside this application, so "next" cannot send a user to another site. */
export function safeNextPath(next: FormDataEntryValue | string | null | undefined): string {
  return typeof next === "string" && next.startsWith("/") && !next.startsWith("//") && !next.includes("\\")
    ? next
    : HOME_PATH;
}
