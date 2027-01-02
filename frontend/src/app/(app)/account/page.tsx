import type { Metadata } from "next";
import { ActionButton } from "@/components/form";
import { DescriptionList, Icon, LinkButton, Note, PageHead, PageSkeleton, Panel, Pill } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { getProfile } from "@/lib/auth";
import { formatDate, formatDateTime, plural } from "@/lib/format";
import type { SessionInfo, TrustedDevice } from "@/lib/types";
import { revokeDevice, revokeSession } from "./actions";
import { ChangePassword, PasswordPrompt } from "./dialogs";
import { Suspense } from "react";

export const metadata: Metadata = { title: "My profile and security" };

async function AccountContent() {
  const [profile, devices, sessions] = await Promise.all([
    getProfile(),
    authedApi<TrustedDevice[]>("/me/trusted-devices"),
    authedApi<SessionInfo[]>("/me/sessions"),
  ]);

  return (
    <>
      <PageHead title="My profile and security" description={profile.roles.join(", ") || profile.userType} />
      <div className="cols">
        <div className="c7 stack">
          <Panel title="Your details" description="Ask an Admin to change your name or email">
            <DescriptionList
              items={[
                ["Full name", profile.fullName],
                ["Email", profile.email],
                ["Account type", profile.userType],
                ["Role", profile.roles.join(", ")],
              ]}
            />
          </Panel>

          <Panel title="Where you are signed in" raw>
            {sessions.ok ? (
              <div className="li">
                {sessions.data.map((session) => (
                  <div key={session.id}>
                    <Icon name={session.clientType === "Mobile" ? "smartphone" : "monitor"} />
                    <span className="cell">
                      <b>{session.isCurrent ? "This browser" : `${session.clientType} session`}</b>
                      <small>
                        {session.ipAddress ?? "Unknown address"}, last active {formatDateTime(session.lastActivityAt)}
                      </small>
                    </span>
                    {session.isCurrent ? <Pill>Active</Pill> : <ActionButton action={revokeSession.bind(null, session.id)}>Sign out</ActionButton>}
                  </div>
                ))}
              </div>
            ) : (
              <div className="bd">
                <Note kind="bad">{sessions.problem.detail}</Note>
              </div>
            )}
          </Panel>

          <Panel title="Remembered devices" description="No code is asked for on these devices" raw>
            {devices.ok && devices.data.length > 0 ? (
              <div className="li">
                {devices.data.map((device) => (
                  <div key={device.id}>
                    <Icon name="shield-check" />
                    <span className="cell">
                      <b>{device.name}</b>
                      <small>
                        Last used {formatDateTime(device.lastUsedAt)}. Remembered until {formatDate(device.expiresAt)}
                      </small>
                    </span>
                    <ActionButton action={revokeDevice.bind(null, device.id)}>Forget</ActionButton>
                  </div>
                ))}
              </div>
            ) : (
              <div className="bd">
                <p className="muted">No devices are remembered. Tick &ldquo;Remember this device&rdquo; when you enter a code to add one.</p>
              </div>
            )}
          </Panel>
        </div>

        <div className="c5 stack">
          <Panel title="Two-factor sign-in">
            <div className="row">
              <span className="sp">Authenticator app</span>
              <Pill>{profile.mfaEnabled ? "On" : "Off"}</Pill>
            </div>
            {profile.mfaEnabled ? (
              <>
                <p className="muted small" style={{ marginTop: 10 }}>
                  {profile.mfaRequired ? "Your role requires it, so it cannot be turned off. " : ""}
                  You have {plural(profile.recoveryCodesLeft, "unused recovery code")}.
                </p>
                <div className="row wrap" style={{ marginTop: 14 }}>
                  <PasswordPrompt
                    kind="codes"
                    button="New recovery codes"
                    title="Create new recovery codes"
                    description="The old codes stop working. Enter your password to continue."
                    submit="Create codes"
                  />
                  {profile.mfaRequired ? null : (
                    <PasswordPrompt
                      kind="disable"
                      button="Turn off"
                      title="Turn off two-factor sign-in"
                      description="Your account will be protected by your password alone. Enter your password to continue."
                      submit="Turn off two-factor"
                      danger
                    />
                  )}
                </div>
              </>
            ) : (
              <div style={{ marginTop: 14 }}>
                <LinkButton small href="/account/two-factor">
                  Turn on
                </LinkButton>
              </div>
            )}
          </Panel>

          <Panel title="Password">
            <p className="muted" style={{ marginBottom: 14 }}>
              At least 12 characters. Last changed {formatDate(profile.passwordChangedAt)}.
            </p>
            <ChangePassword />
          </Panel>
        </div>
      </div>
    </>
  );
}

// The page reads the request (cookies or the link), so it streams in behind this boundary and
// navigation to it stays instant.
export default function AccountPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AccountContent />
    </Suspense>
  );
}
