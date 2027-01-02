import type { Metadata } from "next";
import Link from "next/link";
import { ActionForm, Field } from "@/components/form";
import { requirePendingMfa } from "@/lib/session";
import { redeemRecoveryCode } from "../../actions";
import { Suspense } from "react";
import { AuthSkeleton } from "@/components/ui";

export const metadata: Metadata = { title: "Use a recovery code" };

async function RecoveryCodeContent() {
  await requirePendingMfa();

  return (
    <ActionForm
      action={redeemRecoveryCode}
      submitLabel="Sign in"
      head={
        <div>
          <h1>Use a recovery code</h1>
          <p className="soft">Enter one of the codes you saved when you set up two-factor sign-in. Each code works once.</p>
        </div>
      }
      footer={
        <>
          <Link href="/two-factor">Use my authenticator app instead</Link>
          <p className="muted small">No codes left? Ask an Admin to reset two-factor for your account.</p>
        </>
      }
    >
      <Field name="recoveryCode" label="Recovery code" autoComplete="off" autoCapitalize="none" autoFocus required />
    </ActionForm>
  );
}

// The page reads the request (cookies or the link), so it streams in behind this boundary and
// navigation to it stays instant.
export default function RecoveryCodePage() {
  return (
    <Suspense fallback={<AuthSkeleton />}>
      <RecoveryCodeContent />
    </Suspense>
  );
}
