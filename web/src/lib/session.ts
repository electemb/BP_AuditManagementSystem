import "server-only";
import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import {
  DEVICE_COOKIE,
  MFA_COOKIE,
  RECOVERY_CODES_COOKIE,
  SESSION_COOKIE,
  cookieOptions,
  type Session,
} from "./cookies";
import { seal, unseal } from "./seal";
import type { MfaChallenge, TokenPair } from "./types";

export type PendingMfa = MfaChallenge & { next: string };

const TEN_MINUTES = 10 * 60 * 1000;

export async function getSession(): Promise<Session | null> {
  return unseal<Session>((await cookies()).get(SESSION_COOKIE)?.value);
}

export async function setSession(tokens: TokenPair): Promise<void> {
  // The cookie lives exactly as long as the refresh token: when the session goes idle on
  // the server, the browser drops the cookie too.
  const expires = new Date(tokens.refreshTokenExpiresAt);
  (await cookies()).set(SESSION_COOKIE, await seal(tokens, expires), cookieOptions(expires));
}

export async function clearSession(): Promise<void> {
  const store = await cookies();
  store.delete(SESSION_COOKIE);
  store.delete(MFA_COOKIE);
  store.delete(RECOVERY_CODES_COOKIE);
}

/** The two-factor step in progress, kept between the password page and the code page. */
export async function getPendingMfa(): Promise<PendingMfa | null> {
  return unseal<PendingMfa>((await cookies()).get(MFA_COOKIE)?.value);
}

/** The two-factor step in progress, or back to sign-in when it has timed out. */
export async function requirePendingMfa(): Promise<PendingMfa> {
  const pending = await getPendingMfa();
  if (!pending) {
    redirect("/sign-in?reason=timeout");
  }
  return pending;
}

export async function setPendingMfa(pending: PendingMfa): Promise<void> {
  const expires = new Date(pending.expiresAt);
  (await cookies()).set(MFA_COOKIE, await seal(pending, expires), cookieOptions(expires));
}

export async function clearPendingMfa(): Promise<void> {
  (await cookies()).delete(MFA_COOKIE);
}

/** The "remember this device" token. It skips the code step only together with the password. */
export async function getDeviceToken(): Promise<string | undefined> {
  return (await cookies()).get(DEVICE_COOKIE)?.value;
}

export async function setDeviceToken(token: string, expiresAt: string): Promise<void> {
  (await cookies()).set(DEVICE_COOKIE, token, cookieOptions(new Date(expiresAt)));
}

export async function clearDeviceToken(): Promise<void> {
  (await cookies()).delete(DEVICE_COOKIE);
}

/** Recovery codes are shown once, on the page after they are created. */
export async function setRecoveryCodes(codes: string[]): Promise<void> {
  const expires = new Date(Date.now() + TEN_MINUTES);
  (await cookies()).set(RECOVERY_CODES_COOKIE, await seal({ codes }, expires), cookieOptions(expires));
}

export async function getRecoveryCodes(): Promise<string[] | null> {
  const sealed = await unseal<{ codes: string[] }>((await cookies()).get(RECOVERY_CODES_COOKIE)?.value);
  return sealed?.codes ?? null;
}

export async function clearRecoveryCodes(): Promise<void> {
  (await cookies()).delete(RECOVERY_CODES_COOKIE);
}
