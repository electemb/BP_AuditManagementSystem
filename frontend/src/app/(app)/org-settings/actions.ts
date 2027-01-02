"use server";

import { revalidatePath } from "next/cache";
import { authedApi, toFormState } from "@/lib/api";
import type { FormState, SecurityPolicy } from "@/lib/types";

export async function updateSecurityPolicy(_: FormState, form: FormData): Promise<FormState> {
  const values = {
    mfaRememberDeviceDays: text(form, "mfaRememberDeviceDays"),
    sessionIdleTimeoutMinutes: text(form, "sessionIdleTimeoutMinutes"),
    sessionLifetimeHours: text(form, "sessionLifetimeHours"),
  };

  const numbers = Object.fromEntries(Object.entries(values).map(([name, value]) => [name, Number(value)]));
  const notWhole = Object.entries(numbers).filter(([name, value]) => values[name as keyof typeof values] === "" || !Number.isInteger(value));
  if (notWhole.length > 0) {
    return {
      fieldErrors: Object.fromEntries(notWhole.map(([name]) => [name, ["Enter a whole number."]])),
      values,
    };
  }

  const result = await authedApi<SecurityPolicy>("/admin/security-policy", { method: "PUT", body: numbers });
  if (!result.ok) {
    return toFormState(result.problem, values);
  }

  revalidatePath("/org-settings");
  return { success: "Saved. The new settings apply from the next sign-in.", values };
}

function text(form: FormData, name: string): string {
  const value = form.get(name);
  return typeof value === "string" ? value.trim() : "";
}
