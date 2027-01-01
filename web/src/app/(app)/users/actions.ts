"use server";

import { revalidatePath } from "next/cache";
import { api, authedApi, toFormState } from "@/lib/api";
import type { FormState, UserSummary } from "@/lib/types";

const USERS = "/users";

export async function inviteUser(_: FormState, form: FormData): Promise<FormState> {
  // The role decides the account type, so the Admin chooses one thing, not two.
  const [userType = "", role = ""] = text(form, "role").split("|");
  const values = { email: text(form, "email"), fullName: text(form, "fullName"), role: text(form, "role") };
  if (!role) {
    return { fieldErrors: { role: ["Choose a role."] }, values };
  }

  const result = await authedApi<UserSummary>("/admin/users", {
    method: "POST",
    body: { email: values.email, fullName: values.fullName, userType, roles: [role] },
  });
  if (!result.ok) {
    return toFormState(result.problem, values);
  }

  revalidatePath(USERS);
  return { success: `Invitation sent to ${result.data.fullName}` };
}

export async function changeUserRole(userId: string, _: FormState, form: FormData): Promise<FormState> {
  const role = text(form, "role");
  const result = await authedApi<void>(`/admin/users/${encodeURIComponent(userId)}/roles`, {
    method: "PUT",
    body: { roles: role ? [role] : [] },
  });
  if (!result.ok) {
    return toFormState(result.problem, { role });
  }

  revalidatePath(USERS);
  return { success: "User saved" };
}

export type UserCommand = "suspend" | "reinstate" | "deactivate" | "reset-mfa" | "resend-invitation";
export type CommandResult = { ok: boolean; message: string };

const DONE: Record<UserCommand, string> = {
  suspend: "Access suspended",
  reinstate: "Access restored",
  deactivate: "Access removed",
  "reset-mfa": "Two-factor reset",
  "resend-invitation": "Invitation sent again",
};

export async function runUserCommand(userId: string, command: UserCommand): Promise<CommandResult> {
  const result = await authedApi<void>(`/admin/users/${encodeURIComponent(userId)}/${command}`, { method: "POST" });
  if (!result.ok) {
    return { ok: false, message: result.problem.detail };
  }
  revalidatePath(USERS);
  return { ok: true, message: DONE[command] };
}

/** Sends the same reset link the person would get from "Forgot password". */
export async function sendPasswordReset(email: string): Promise<CommandResult> {
  const result = await api<void>("/auth/password/forgot", { method: "POST", body: { email } });
  return result.ok ? { ok: true, message: `Reset link sent to ${email}` } : { ok: false, message: result.problem.detail };
}

function text(form: FormData, name: string): string {
  const value = form.get(name);
  return typeof value === "string" ? value.trim() : "";
}
