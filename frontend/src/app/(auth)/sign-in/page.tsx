import type { Metadata } from "next";
import Link from "next/link";
import { ActionForm, Field, PasswordField } from "@/components/form";
import { AuthSkeleton, Note } from "@/components/ui";
import { signIn } from "../actions";
import { Suspense } from "react";

export const metadata: Metadata = { title: "Sign in" };

const REASONS: Record<string, { kind: "ok" | "warn"; text: string }> = {
  expired: { kind: "warn", text: "You were signed out because your session ended. Sign in to continue." },
  timeout: { kind: "warn", text: "That sign-in attempt took too long. Start again." },
  locked: { kind: "warn", text: "Too many failed attempts. Wait 15 minutes, then try again." },
  "password-set": { kind: "ok", text: "Password set. Sign in to continue." },
};

async function SignInContent({ searchParams }: { searchParams: Promise<{ next?: string; reason?: string }> }) {
  const { next, reason } = await searchParams;
  const notice = reason ? REASONS[reason] : undefined;

  return (
    <ActionForm
      action={signIn}
      submitLabel="Sign in"
      head={
        <>
          <div>
            <h1>Sign in</h1>
            <p className="soft">Use your work account.</p>
          </div>
          {notice ? <Note kind={notice.kind}>{notice.text}</Note> : null}
        </>
      }
    >
      <input type="hidden" name="next" value={next ?? ""} />
      <div className="fstack" style={{ gap: 18 }}>
        <Field name="email" label="Work email" type="email" autoComplete="username" inputMode="email" placeholder="name@company.com" autoFocus required />
        <PasswordField name="password" label="Password" />
      </div>
      <div className="row">
        <span className="sp" />
        <Link href="/forgot-password">Forgot password?</Link>
      </div>
    </ActionForm>
  );
}

// The page reads the request (cookies or the link), so it streams in behind this boundary and
// navigation to it stays instant.
export default function SignInPage(props: { searchParams: Promise<{ next?: string; reason?: string }> }) {
  return (
    <Suspense fallback={<AuthSkeleton />}>
      <SignInContent {...props} />
    </Suspense>
  );
}
