import type { Metadata } from "next";
import Link from "next/link";
import { ActionForm, CodeBoxes } from "@/components/form";
import { requirePendingMfa } from "@/lib/session";
import { verifyCode } from "../actions";
import { RememberDevice } from "./shared";
import { Suspense } from "react";
import { AuthSkeleton } from "@/components/ui";

export const metadata: Metadata = { title: "Two-factor code" };

async function TwoFactorContent() {
  const pending = await requirePendingMfa();

  return (
    <ActionForm
      action={verifyCode}
      submitLabel="Verify"
      head={
        <div>
          <h1>Enter your code</h1>
          <p className="soft">Open your authenticator app and type the 6-digit code.</p>
        </div>
      }
      footer={
        <div className="row">
          <Link href="/two-factor/recovery">Use a recovery code</Link>
          <span className="sp" />
          <Link href="/sign-in">Back to sign in</Link>
        </div>
      }
    >
      <CodeBoxes />
      <RememberDevice days={pending.rememberDeviceDays} />
    </ActionForm>
  );
}

// The page reads the request (cookies or the link), so it streams in behind this boundary and
// navigation to it stays instant.
export default function TwoFactorPage() {
  return (
    <Suspense fallback={<AuthSkeleton />}>
      <TwoFactorContent />
    </Suspense>
  );
}
