"use server";

import { redirect } from "next/navigation";
import { api, toFormState, type Problem } from "@/lib/api";
import { SIGN_IN_PATH, safeNextPath } from "@/lib/cookies";
import {
  clearPendingMfa,
  clearSession,
  getDeviceToken,
  requirePendingMfa,
  getSession,
  setDeviceToken,
  setPendingMfa,
  setRecoveryCodes,
  setSession,
} from "@/lib/session";
import type { AuthResponse, FormState } from "@/lib/types";

const CHALLENGE_GONE = new Set(["auth.challenge_expired", "auth.locked_out"]);

export async function signIn(_: FormState, form: FormData): Promise<FormState> {
  const email = text(form, "email");
  const next = safeNextPath(form.get("next"));

  const result = await api<AuthResponse>("/auth/login", {
    method: "POST",
    body: { email, password: text(form, "password"), trustedDeviceToken: await getDeviceToken() },
  });

  if (!result.ok) {
    return toFormState(result.problem, { email });
  }
  return continueSignIn(result.data, next);
}

export async function verifyCode(_: FormState, form: FormData): Promise<FormState> {
  const pending = await requirePendingMfa();
  const result = await api<AuthResponse>("/auth/mfa/verify", {
    method: "POST",
    body: {
      challengeToken: pending.challengeToken,
      code: text(form, "code"),
      rememberDevice: form.get("rememberDevice") === "on",
    },
  });

  return result.ok ? continueSignIn(result.data, pending.next) : challengeFailure(result.problem);
}

export async function redeemRecoveryCode(_: FormState, form: FormData): Promise<FormState> {
  const pending = await requirePendingMfa();
  const result = await api<AuthResponse>("/auth/mfa/recovery", {
    method: "POST",
    body: { challengeToken: pending.challengeToken, recoveryCode: text(form, "recoveryCode") },
  });

  return result.ok ? continueSignIn(result.data, pending.next) : challengeFailure(result.problem);
}

export async function confirmEnrollment(_: FormState, form: FormData): Promise<FormState> {
  const pending = await requirePendingMfa();
  const result = await api<AuthResponse>("/auth/mfa/enrollment/confirm", {
    method: "POST",
    body: {
      challengeToken: pending.challengeToken,
      code: text(form, "code"),
      rememberDevice: form.get("rememberDevice") === "on",
    },
  });

  return result.ok ? continueSignIn(result.data, pending.next) : challengeFailure(result.problem);
}

export async function requestPasswordReset(_: FormState, form: FormData): Promise<FormState> {
  const email = text(form, "email");
  const result = await api<void>("/auth/password/forgot", { method: "POST", body: { email } });
  if (!result.ok) {
    return toFormState(result.problem, { email });
  }
  // The same message whether or not the address has an account.
  return { success: `If ${email} has an account, a link to set a new password is on its way. It works for 24 hours.` };
}

export async function setPassword(_: FormState, form: FormData): Promise<FormState> {
  const newPassword = text(form, "newPassword");
  if (newPassword !== text(form, "confirmPassword")) {
    return { fieldErrors: { confirmPassword: ["The two passwords do not match."] } };
  }

  const result = await api<void>("/auth/password/reset", {
    method: "POST",
    body: { userId: text(form, "uid"), token: text(form, "token"), newPassword },
  });
  if (!result.ok) {
    return toFormState(result.problem);
  }

  await clearSession();
  redirect(`${SIGN_IN_PATH}?reason=password-set`);
}

export async function signOut(): Promise<void> {
  const session = await getSession();
  if (session) {
    await api<void>("/auth/logout", { method: "POST", body: { refreshToken: session.refreshToken } });
  }
  await clearSession();
  redirect(SIGN_IN_PATH);
}

/** Stores what the API returned and moves to the next step. Always ends in a redirect. */
async function continueSignIn(auth: AuthResponse, next: string): Promise<never> {
  if (auth.status !== "authenticated" || !auth.tokens) {
    await setPendingMfa({ ...auth.mfa!, next });
    redirect(auth.status === "mfa_enrollment_required" ? "/two-factor/setup" : "/two-factor");
  }

  await setSession(auth.tokens);
  await clearPendingMfa();
  if (auth.trustedDevice) {
    await setDeviceToken(auth.trustedDevice.token, auth.trustedDevice.expiresAt);
  }
  if (auth.recoveryCodes?.length) {
    await setRecoveryCodes(auth.recoveryCodes);
    redirect(`/account/recovery-codes?next=${encodeURIComponent(next)}`);
  }
  redirect(next);
}

async function challengeFailure(problem: Problem): Promise<FormState> {
  if (CHALLENGE_GONE.has(problem.code)) {
    await clearPendingMfa();
    redirect(`${SIGN_IN_PATH}?reason=${problem.code === "auth.locked_out" ? "locked" : "timeout"}`);
  }
  return toFormState(problem);
}

function text(form: FormData, name: string): string {
  const value = form.get(name);
  return typeof value === "string" ? value.trim() : "";
}
