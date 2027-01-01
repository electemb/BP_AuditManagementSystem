"use client";

import { useState } from "react";
import { FormOverlay, Section, SelectInput, TextInput, useFormModel } from "@/components/fields";
import { ConfirmBox, Overlay, useToast } from "@/components/overlay";
import { Button, Note } from "@/components/ui";
import { EMAIL, MESSAGES } from "@/lib/checks";
import type { ClientOptions, EnrollmentLink, EnrollmentListItem } from "@/lib/client-types";
import { formatDate } from "@/lib/format";
import { createEnrollmentLink, holdEnrollment, resumeEnrollment, submitEnrollment, type LinkInput } from "./actions";

export type EnrollmentDialog =
  | { kind: "hold"; enrollment: EnrollmentListItem }
  | { kind: "link" };

/** Submit and resume need no questions, so they run as soon as they are chosen. */
export function useEnrollmentMoves() {
  const toast = useToast();
  const report = (result: { ok: true; message: string } | { ok: false; error: string }) => toast(result.ok ? result.message : result.error, !result.ok);
  return {
    submit: async (enrollment: EnrollmentListItem) => report(await submitEnrollment(enrollment.id)),
    resume: async (enrollment: EnrollmentListItem) => report(await resumeEnrollment(enrollment.id)),
  };
}

export function EnrollmentDialogs({
  dialog,
  options,
  onClose,
}: {
  dialog: EnrollmentDialog | null;
  options: ClientOptions;
  onClose: () => void;
}) {
  const toast = useToast();
  const report = (result: { ok: true; message: string } | { ok: false; error: string }) => toast(result.ok ? result.message : result.error, !result.ok);

  switch (dialog?.kind) {
    case "hold":
      return (
        <ConfirmBox
          title={`Put ${dialog.enrollment.number} on hold?`}
          description="Research stops until the enrollment is resumed."
          reasonLabel="Reason"
          confirmLabel="Put on hold"
          onClose={onClose}
          onConfirm={async (reason) => report(await holdEnrollment(dialog.enrollment.id, reason))}
        />
      );
    case "link":
      return <LinkForm options={options} onClose={onClose} />;
    default:
      return null;
  }
}

function LinkForm({ options, onClose }: { options: ClientOptions; onClose: () => void }) {
  const toast = useToast();
  const [link, setLink] = useState<EnrollmentLink | null>(null);
  const form = useFormModel<LinkInput>({ contactName: "", email: "", schemeCode: "", expiresInDays: "7" }, (values) => {
    const errors: Record<string, string> = {};
    if (!values.contactName.trim()) errors.contactName = "Enter the contact name.";
    if (!EMAIL.test(values.email.trim())) errors.email = MESSAGES.email;
    if (!values.schemeCode) errors.schemeCode = "Choose a scheme.";
    return errors;
  });

  if (link) {
    const url = `${window.location.origin}/client/enrollment/${link.token}`;
    return (
      <Overlay
        title={`Link ready for ${link.contactName}`}
        description={`It works once and stops working on ${formatDate(link.expiresAt)}.`}
        onClose={onClose}
        footer={
          <>
            <Button onClick={onClose}>Done</Button>
            <Button
              kind="p"
              icon="copy"
              onClick={async () => {
                try {
                  await navigator.clipboard.writeText(url);
                  toast("Link copied");
                } catch {
                  toast("The link could not be copied. Select it and copy it by hand.", true);
                }
              }}
            >
              Copy link
            </Button>
          </>
        }
      >
        <div className="bd">
          <div className="stack">
            <Note>Email from this application is not set up yet. Copy the link and send it to the client yourself. It cannot be shown again.</Note>
            <div className="f s12">
              <label htmlFor="enrollment-link">Enrollment link</label>
              <input id="enrollment-link" className="in" readOnly value={url} onFocus={(event) => event.target.select()} />
            </div>
          </div>
        </div>
      </Overlay>
    );
  }

  return (
    <FormOverlay
      form={form}
      title="Send an enrollment link"
      description="The client fills in the form without an account. The link works once."
      submitLabel="Create link"
      onClose={onClose}
      onSubmit={() => form.submit(createEnrollmentLink, (_, created) => setLink(created))}
    >
      <Section>
        <TextInput form={form} name="contactName" label="Contact name" required />
        <TextInput form={form} name="email" type="email" label="Email" required />
        <SelectInput
          form={form}
          name="schemeCode"
          label="Scheme"
          required
          options={options.schemes.filter((scheme) => scheme.isLive).map((scheme) => ({ value: scheme.code, label: scheme.name }))}
        />
        <SelectInput
          form={form}
          name="expiresInDays"
          label="Link expires after"
          placeholder={null}
          options={[
            { value: "3", label: "3 days" },
            { value: "7", label: "7 days" },
            { value: "14", label: "14 days" },
          ]}
        />
      </Section>
    </FormOverlay>
  );
}
