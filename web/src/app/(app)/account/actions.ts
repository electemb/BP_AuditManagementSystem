"use server";

import { revalidatePath } from "next/cache";
import { redirect } from "next/navigation";
import { authedApi, toFormState } from "@/lib/api";
import { clearDeviceToken, clearRecoveryCodes, setRecoveryCodes } from "@/lib/session";
import { safeNextPath } from "@/lib/cookies";
import type { FormState } from "@/lib/types";

const ACCOUNT = "/account";

export async function changePassword(_: FormState, form: FormData): Promise<FormState> {
  const newPassword = text(form, "newPassword");
  if (newPassword !== text(form, "confirmPassword")) {
    return { fieldErrors: { confirmPassword: ["The two passwords do not match."] } };
  }

  const result = await authedApi<void>("/me/password", {
    method: "POST",
    body: { currentPassword: text(form, "currentPassword"), newPassword },
  });
  if (!result.ok) {
    return toFormState(result.problem);
  }

  // The API forgets every remembered device when the password changes.
  await clearDeviceToken();
  revalidatePath(ACCOUNT);
  return { success: "Your password is changed. Your other sessions were signed out." };
}

export async function enableTwoFactor(_: FormState, form: FormData): Promise<FormState> {
  const result = await authedApi<{ recoveryCodes: string[] }>("/me/mfa/enable", {
    method: "POST",
    body: { code: text(form, "code") },
  });
  if (!result.ok) {
    return toFormState(result.problem);
  }

  await setRecoveryCodes(result.data.recoveryCodes);
  redirect("/account/recovery-codes");
}

export async function disableTwoFactor(_: FormState, form: FormData): Promise<FormState> {
  const result = await authedApi<void>("/me/mfa/disable", {
    method: "POST",
    body: { password: text(form, "password") },
  });
  if (!result.ok) {
    return toFormState(result.problem);
  }

  await clearDeviceToken();
  revalidatePath(ACCOUNT);
  return { success: "Two-factor authentication is turned off." };
}

export async function regenerateRecoveryCodes(_: FormState, form: FormData): Promise<FormState> {
  const result = await authedApi<{ recoveryCodes: string[] }>("/me/mfa/recovery-codes", {
    method: "POST",
    body: { password: text(form, "password") },
  });
  if (!result.ok) {
    return toFormState(result.problem);
  }

  await setRecoveryCodes(result.data.recoveryCodes);
  redirect("/account/recovery-codes");
}

export async function finishRecoveryCodes(next: string): Promise<void> {
  await clearRecoveryCodes();
  redirect(safeNextPath(next));
}

export async function revokeDevice(deviceId: string): Promise<void> {
  await authedApi<void>(`/me/trusted-devices/${encodeURIComponent(deviceId)}`, { method: "DELETE" });
  revalidatePath(ACCOUNT);
}

export async function revokeSession(sessionId: string): Promise<void> {
  await authedApi<void>(`/me/sessions/${encodeURIComponent(sessionId)}`, { method: "DELETE" });
  revalidatePath(ACCOUNT);
}

function text(form: FormData, name: string): string {
  const value = form.get(name);
  return typeof value === "string" ? value.trim() : "";
}
