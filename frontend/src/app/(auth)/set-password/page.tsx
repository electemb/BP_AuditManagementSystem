import type { Metadata } from "next";
import Link from "next/link";
import { ActionForm, PasswordField } from "@/components/form";
import { AuthSkeleton, Note } from "@/components/ui";
import { setPassword } from "../actions";
import { Suspense } from "react";

export const metadata: Metadata = { title: "Set your password" };

async function SetPasswordContent({ searchParams }: { searchParams: Promise<{ uid?: string; token?: string }> }) {
  const { uid, token } = await searchParams;

  if (!uid || !token) {
    return (
      <div className="box">
        <h1>This link is not complete</h1>
        <Note kind="warn">Open the link from your email again, or ask for a new one.</Note>
        <Link href="/forgot-password">Send me a new link</Link>
      </div>
    );
  }

  return (
    <ActionForm
      action={setPassword}
      submitLabel="Set password"
      head={
        <div>
          <h1>Set your password</h1>
          <p className="soft">You were invited to Blue Planet Assurance. Choose a password to finish.</p>
        </div>
      }
    >
      <input type="hidden" name="uid" value={uid} />
      <input type="hidden" name="token" value={token} />
      <div className="fstack" style={{ gap: 18 }}>
        <PasswordField name="newPassword" label="New password" autoComplete="new-password" minLength={12} hint="At least 12 characters" autoFocus />
        <PasswordField name="confirmPassword" label="New password again" autoComplete="new-password" minLength={12} />
      </div>
    </ActionForm>
  );
}

// The page reads the request (cookies or the link), so it streams in behind this boundary and
// navigation to it stays instant.
export default function SetPasswordPage(props: { searchParams: Promise<{ uid?: string; token?: string }> }) {
  return (
    <Suspense fallback={<AuthSkeleton />}>
      <SetPasswordContent {...props} />
    </Suspense>
  );
}
