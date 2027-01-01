import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { AuthenticatorSetup } from "@/components/authenticator-setup";
import { ActionForm, Field } from "@/components/form";
import { api } from "@/lib/api";
import { requirePendingMfa } from "@/lib/session";
import type { MfaSetup } from "@/lib/types";
import { confirmEnrollment } from "../../actions";
import { RememberDevice } from "../shared";
import { Suspense } from "react";
import { AuthSkeleton } from "@/components/ui";

export const metadata: Metadata = { title: "Set up two-factor sign-in" };

async function TwoFactorSetupContent() {
  const pending = await requirePendingMfa();
  const setup = await api<MfaSetup>("/auth/mfa/enrollment/start", {
    method: "POST",
    body: { challengeToken: pending.challengeToken },
  });
  if (!setup.ok) {
    redirect("/sign-in?reason=timeout");
  }

  return (
    <ActionForm
      action={confirmEnrollment}
      submitLabel="Turn on two-factor"
      head={
        <>
          <div>
            <h1>Set up two-factor sign-in</h1>
            <p className="soft">Two-factor sign-in is required for your role. Scan the code with an authenticator app.</p>
          </div>
          <AuthenticatorSetup setup={setup.data} />
        </>
      }
    >
      <Field
        name="code"
        label="6-digit code"
        inputMode="numeric"
        autoComplete="one-time-code"
        pattern="[0-9 ]*"
        maxLength={7}
        placeholder="000000"
        hint="Open your authenticator app and enter the current code."
        autoFocus
        required
      />
      <RememberDevice days={pending.rememberDeviceDays} />
    </ActionForm>
  );
}

// The page reads the request (cookies or the link), so it streams in behind this boundary and
// navigation to it stays instant.
export default function TwoFactorSetupPage() {
  return (
    <Suspense fallback={<AuthSkeleton />}>
      <TwoFactorSetupContent />
    </Suspense>
  );
}
