"use client";

import { useState } from "react";
import { OverlayForm, PasswordField } from "@/components/form";
import { Overlay, useToast } from "@/components/overlay";
import { Button } from "@/components/ui";
import { changePassword, disableTwoFactor, regenerateRecoveryCodes } from "./actions";

export function ChangePassword() {
  const [open, setOpen] = useState(false);
  const toast = useToast();

  return (
    <>
      <Button small onClick={() => setOpen(true)}>
        Change password
      </Button>
      {open ? (
        <Overlay title="Change password" description="Your other sessions are signed out and remembered devices are forgotten." onClose={() => setOpen(false)}>
          <OverlayForm
            action={changePassword}
            submitLabel="Change password"
            onCancel={() => setOpen(false)}
            onSuccess={() => {
              setOpen(false);
              toast("Password changed");
            }}
          >
            <PasswordField name="currentPassword" label="Current password" />
            <PasswordField name="newPassword" label="New password" autoComplete="new-password" minLength={12} hint="At least 12 characters" />
            <PasswordField name="confirmPassword" label="New password again" autoComplete="new-password" minLength={12} />
          </OverlayForm>
        </Overlay>
      ) : null}
    </>
  );
}

const ACTIONS = { codes: regenerateRecoveryCodes, disable: disableTwoFactor };

/** A button that asks for the password again before a sensitive change. */
export function PasswordPrompt({
  kind,
  button,
  title,
  description,
  submit,
  danger,
}: {
  kind: keyof typeof ACTIONS;
  button: string;
  title: string;
  description: string;
  submit: string;
  danger?: boolean;
}) {
  const [open, setOpen] = useState(false);
  const toast = useToast();

  return (
    <>
      <Button small kind={danger ? "d" : ""} onClick={() => setOpen(true)}>
        {button}
      </Button>
      {open ? (
        <Overlay title={title} description={description} size="sm" onClose={() => setOpen(false)}>
          <OverlayForm
            action={ACTIONS[kind]}
            submitLabel={submit}
            submitKind={danger ? "dd" : "p"}
            onCancel={() => setOpen(false)}
            onSuccess={(message) => {
              setOpen(false);
              toast(message);
            }}
          >
            <PasswordField name="password" label="Your password" />
          </OverlayForm>
        </Overlay>
      ) : null}
    </>
  );
}
