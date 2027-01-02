"use client";

import { useState } from "react";
import { Field, OverlayForm, SelectField } from "@/components/form";
import { Grid, type GridColumn } from "@/components/grid";
import { ConfirmBox, Overlay, useToast } from "@/components/overlay";
import { Button, Note, PageHead, Pill, Who } from "@/components/ui";
import { formatDateTime } from "@/lib/format";
import type { Role, UserSummary } from "@/lib/types";
import { changeUserRole, inviteUser, runUserCommand, sendPasswordReset, type CommandResult, type UserCommand } from "./actions";

const STATUS: Record<UserSummary["status"], string> = {
  Invited: "Pending",
  Active: "Active",
  Suspended: "Suspended",
  Deactivated: "Ended",
};

const COLUMNS: GridColumn<UserSummary>[] = [
  { key: "name", label: "User", value: (u) => `${u.fullName} ${u.email}`, render: (u) => <Who name={u.fullName} sub={u.email} /> },
  { key: "role", label: "Role", value: (u) => u.roles.join(", ") },
  { key: "tfa", label: "Two-factor", value: (u) => (u.mfaEnabled ? "On" : "Off"), render: (u) => <Pill>{u.mfaEnabled ? "On" : "Off"}</Pill> },
  { key: "type", label: "Account type", hidden: true, value: (u) => u.userType },
  {
    key: "last",
    label: "Last sign-in",
    value: (u) => u.lastSignInAt ?? "",
    render: (u) => (u.lastSignInAt ? <span className="nw num">{formatDateTime(u.lastSignInAt)}</span> : <span className="muted">Never</span>),
  },
  { key: "status", label: "Status", value: (u) => STATUS[u.status], render: (u) => <Pill>{STATUS[u.status]}</Pill> },
];

const SEGMENTS = [
  { label: "All" },
  { label: "Active", test: (u: UserSummary) => u.status === "Active" },
  { label: "Pending", test: (u: UserSummary) => u.status === "Invited" },
  { label: "Without two-factor", test: (u: UserSummary) => !u.mfaEnabled && u.status !== "Deactivated" },
  { label: "Ended", test: (u: UserSummary) => u.status === "Deactivated" },
];

type Dialog =
  | { kind: "invite" }
  | { kind: "edit"; user: UserSummary }
  | { kind: "confirm"; user: UserSummary; command: UserCommand; title: string; text: string; button: string };

export function UsersScreen({ users, roles, canManage, selfId }: { users: UserSummary[]; roles: Role[]; canManage: boolean; selfId: string }) {
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const toast = useToast();
  const close = () => setDialog(null);

  async function run(work: Promise<CommandResult>) {
    const result = await work;
    toast(result.message, !result.ok);
  }

  function saved(message: string) {
    close();
    toast(message);
  }

  function actions(user: UserSummary) {
    const self = user.id === selfId;
    const ask = (command: UserCommand, title: string, text: string, button: string) => () => setDialog({ kind: "confirm", user, command, title, text, button });
    return [
      user.status !== "Deactivated" && { label: "Edit user", icon: "pencil", onSelect: () => setDialog({ kind: "edit", user }) },
      user.status === "Invited" && { label: "Resend invitation", icon: "mail", onSelect: () => run(runUserCommand(user.id, "resend-invitation")) },
      user.status === "Active" && { label: "Send password reset", icon: "mail", onSelect: () => run(sendPasswordReset(user.email)) },
      user.mfaEnabled && !self && {
        label: "Reset two-factor",
        icon: "key-round",
        onSelect: ask("reset-mfa", "Reset two-factor?", `${user.fullName} must set it up again at the next sign-in.`, "Reset two-factor"),
      },
      user.status === "Active" && !self && {
        label: "Suspend access",
        icon: "pause",
        onSelect: ask("suspend", `Suspend ${user.fullName}\u2019s access?`, "They are signed out at once. You can restore access later.", "Suspend access"),
      },
      user.status === "Suspended" && { label: "Restore access", icon: "play", onSelect: () => run(runUserCommand(user.id, "reinstate")) },
      user.status !== "Deactivated" && !self && {
        label: "Remove access",
        icon: "user-x",
        danger: true,
        onSelect: ask("deactivate", `Remove ${user.fullName}\u2019s access?`, "They are signed out at once. Their history is kept.", "Remove access"),
      },
    ];
  }

  return (
    <>
      <PageHead
        title="Users"
        description="Who can sign in, and what they can reach."
        actions={
          canManage ? (
            <Button kind="p" icon="user-plus" onClick={() => setDialog({ kind: "invite" })}>
              Invite user
            </Button>
          ) : null
        }
      />
      <Grid
        name="Users"
        rows={users}
        rowId={(user) => user.id}
        columns={COLUMNS}
        placeholder="Search name or email"
        sort={["name", 1]}
        segments={SEGMENTS}
        filters={[{ key: "role", label: "Role" }]}
        actions={canManage ? actions : undefined}
        onOpen={canManage ? (user) => user.status !== "Deactivated" && setDialog({ kind: "edit", user }) : undefined}
      />

      {dialog?.kind === "invite" ? <InviteUser roles={roles} onClose={close} onSaved={saved} /> : null}
      {dialog?.kind === "edit" ? <EditUser user={dialog.user} roles={roles} onClose={close} onSaved={saved} /> : null}
      {dialog?.kind === "confirm" ? (
        <ConfirmBox
          title={dialog.title}
          description={dialog.text}
          confirmLabel={dialog.button}
          danger
          onClose={close}
          onConfirm={() => run(runUserCommand(dialog.user.id, dialog.command))}
        />
      ) : null}
    </>
  );
}

function TwoFactorNote({ role }: { role: Role | undefined }) {
  if (!role) return null;
  return (
    <div className="f s12">
      <Note icon="shield-check">{role.requiresMfa ? "Two-factor sign-in is required for this role." : "Two-factor sign-in is optional for this role."}</Note>
    </div>
  );
}

function InviteUser({ roles, onClose, onSaved }: { roles: Role[]; onClose: () => void; onSaved: (message: string) => void }) {
  const [picked, setPicked] = useState("");
  const options = roles.map((role) => ({ value: `${role.assignableTo}|${role.name}`, label: role.name }));

  return (
    <Overlay drawer title="Invite user" description="They get an email to set a password." onClose={onClose}>
      <OverlayForm action={inviteUser} submitLabel="Send invitation" onCancel={onClose} onSuccess={onSaved}>
        <Field name="fullName" label="Full name" span={6} autoComplete="off" required />
        <Field name="email" label="Work email" span={6} type="email" autoComplete="off" required />
        <SelectField name="role" label="Role" span={12} options={options} placeholder="Choose" required onChange={(event) => setPicked(event.target.value)} />
        <TwoFactorNote role={roles.find((role) => `${role.assignableTo}|${role.name}` === picked)} />
      </OverlayForm>
    </Overlay>
  );
}

function EditUser({ user, roles, onClose, onSaved }: { user: UserSummary; roles: Role[]; onClose: () => void; onSaved: (message: string) => void }) {
  // An account keeps its type, so only roles meant for that type are offered.
  const options = roles.filter((role) => role.assignableTo === user.userType).map((role) => ({ value: role.name, label: role.name }));
  const [picked, setPicked] = useState(user.roles[0] ?? "");

  return (
    <Overlay drawer title="Edit user" description={user.fullName} onClose={onClose}>
      <OverlayForm action={changeUserRole.bind(null, user.id)} submitLabel="Save changes" onCancel={onClose} onSuccess={onSaved}>
        <Field name="fullName" label="Full name" span={6} defaultValue={user.fullName} readOnly />
        <Field name="email" label="Work email" span={6} type="email" defaultValue={user.email} readOnly />
        <SelectField name="role" label="Role" span={12} options={options} defaultValue={user.roles[0] ?? ""} required onChange={(event) => setPicked(event.target.value)} />
        <TwoFactorNote role={roles.find((role) => role.name === picked)} />
      </OverlayForm>
    </Overlay>
  );
}
