import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { AuthenticatorSetup } from "@/components/authenticator-setup";
import { ActionForm, Field } from "@/components/form";
import { PageHead, PageSkeleton, Panel } from "@/components/ui";
import { authedApi } from "@/lib/api";
import type { MfaSetup } from "@/lib/types";
import { enableTwoFactor } from "../actions";
import { Suspense } from "react";

export const metadata: Metadata = { title: "Set up two-factor sign-in" };

async function AccountTwoFactorContent() {
  const setup = await authedApi<MfaSetup>("/me/mfa/setup", { method: "POST" });
  if (!setup.ok) {
    // Already set up, most likely.
    redirect("/account");
  }

  return (
    <>
      <PageHead
        title="Set up two-factor sign-in"
        description="Scan the code with an authenticator app."
        crumbs={[["My profile and security", "/account"]]}
      />
      <div style={{ maxWidth: 440 }}>
        <Panel>
          <ActionForm action={enableTwoFactor} submitLabel="Turn on two-factor" className="stack" head={<AuthenticatorSetup setup={setup.data} />}>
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
          </ActionForm>
        </Panel>
      </div>
    </>
  );
}

// The page reads the request (cookies or the link), so it streams in behind this boundary and
// navigation to it stays instant.
export default function AccountTwoFactorPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AccountTwoFactorContent />
    </Suspense>
  );
}
