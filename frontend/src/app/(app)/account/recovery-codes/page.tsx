import type { Metadata } from "next";
import { redirect } from "next/navigation";
import { ActionButton } from "@/components/form";
import { Note, PageHead, PageSkeleton, Panel } from "@/components/ui";
import { getRecoveryCodes } from "@/lib/session";
import { finishRecoveryCodes } from "../actions";
import { Suspense } from "react";

export const metadata: Metadata = { title: "Recovery codes" };

async function RecoveryCodesContent({ searchParams }: { searchParams: Promise<{ next?: string }> }) {
  const [{ next }, codes] = await Promise.all([searchParams, getRecoveryCodes()]);
  if (!codes) {
    redirect("/account");
  }

  return (
    <>
      <PageHead title="Save your recovery codes" description="If you lose your phone, one of these codes lets you sign in. Each works once." />
      <div style={{ maxWidth: 440 }}>
        <Panel>
          <div className="stack">
            <Note kind="warn">
              <b>This is the only time they are shown.</b> Print them or keep them in a password manager, not with your password.
            </Note>
            <ul className="codes">
              {codes.map((code) => (
                <li key={code}>{code}</li>
              ))}
            </ul>
            <ActionButton action={finishRecoveryCodes.bind(null, next ?? "/account")} kind="p" small={false} wide>
              I have saved them
            </ActionButton>
          </div>
        </Panel>
      </div>
    </>
  );
}

// The page reads the request (cookies or the link), so it streams in behind this boundary and
// navigation to it stays instant.
export default function RecoveryCodesPage(props: { searchParams: Promise<{ next?: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <RecoveryCodesContent {...props} />
    </Suspense>
  );
}
