"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { FormOverlay, Section, SelectInput, TextArea, TextInput, useFormModel } from "@/components/fields";
import { ConfirmBox, Overlay, useToast } from "@/components/overlay";
import { Button, Note } from "@/components/ui";
import { EMAIL, MESSAGES } from "@/lib/checks";
import type { ClientOptions, CompanyListItem, EnrollmentLink, EnrollmentListItem, Facility } from "@/lib/client-types";
import { formatDate } from "@/lib/format";
import {
  createEnrollmentLink,
  deleteEnrollment,
  holdEnrollment,
  resumeEnrollment,
  submitEnrollment,
  updateEnrollment,
  type EnrollmentEdit,
  type LinkInput,
} from "./actions";
import { SOURCE_LABELS } from "./application-model";

export type EnrollmentDialog =
  | { kind: "edit"; enrollment: EnrollmentListItem }
  | { kind: "hold"; enrollment: EnrollmentListItem }
  | { kind: "delete"; enrollment: EnrollmentListItem }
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

/** The companies and facilities the edit form chooses from. */
export type EnrollmentLookups = { companies: CompanyListItem[]; facilities: Facility[] };

export function EnrollmentDialogs({
  dialog,
  options,
  lookups,
  onDialog,
  onClose,
  afterDelete,
}: {
  dialog: EnrollmentDialog | null;
  options: ClientOptions;
  lookups: EnrollmentLookups;
  /** Lets one dialog hand over to another, such as delete offering a hold instead. */
  onDialog: (dialog: EnrollmentDialog) => void;
  onClose: () => void;
  afterDelete?: string;
}) {
  const toast = useToast();
  const router = useRouter();
  const report = (result: { ok: true; message: string } | { ok: false; error: string }) => toast(result.ok ? result.message : result.error, !result.ok);

  switch (dialog?.kind) {
    case "edit":
      return (
        <EditForm
          enrollment={dialog.enrollment}
          options={options}
          lookups={lookups}
          onClose={onClose}
          onSaved={(message) => {
            onClose();
            toast(message);
          }}
        />
      );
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
    case "delete":
      return dialog.enrollment.isLocked ? (
        <Overlay
          title={`${dialog.enrollment.number} cannot be deleted`}
          size="sm"
          onClose={onClose}
          footer={
            <>
              <Button onClick={onClose}>Close</Button>
              {dialog.enrollment.canBePutOnHold ? (
                <Button kind="p" onClick={() => onDialog({ kind: "hold", enrollment: dialog.enrollment })}>
                  Put on hold
                </Button>
              ) : null}
            </>
          }
        >
          <div className="bd">
            <p className="soft">
              Research has started on it. Deleting it would break those records.
              {dialog.enrollment.canBePutOnHold ? " You can put it on hold instead." : ""}
            </p>
          </div>
        </Overlay>
      ) : (
        <ConfirmBox
          title={`Delete ${dialog.enrollment.number}?`}
          description={`The request from ${dialog.enrollment.companyName} will be removed. The company, its facility and its documents stay. This cannot be undone.`}
          confirmLabel="Delete enrollment"
          danger
          onClose={onClose}
          onConfirm={async () => {
            const result = await deleteEnrollment(dialog.enrollment.id);
            report(result);
            if (result.ok && afterDelete) router.push(afterDelete);
          }}
        />
      );
    case "link":
      return <LinkForm options={options} onClose={onClose} />;
    default:
      return null;
  }
}

function EditForm({
  enrollment,
  options,
  lookups,
  onClose,
  onSaved,
}: {
  enrollment: EnrollmentListItem;
  options: ClientOptions;
  lookups: EnrollmentLookups;
  onClose: () => void;
  onSaved: (message: string) => void;
}) {
  const form = useFormModel<EnrollmentEdit>({
    facilityId: enrollment.facilityId,
    schemeCode: enrollment.schemeCode,
    payingCompanyId: enrollment.payingCompanyId,
    ownerId: enrollment.ownerId ?? "",
    source: enrollment.source,
    scopeNotes: enrollment.scopeNotes ?? "",
  });
  const locked = enrollment.isLocked;
  const facilities = lookups.facilities.filter((facility) => facility.companyId === enrollment.companyId);
  const payers = lookups.companies.filter((company) => company.id === enrollment.companyId || company.relationship === "Brand");
  const schemes = options.schemes.filter((scheme) => scheme.isLive || scheme.code === enrollment.schemeCode);
  const owners = options.owners.some((owner) => owner.id === enrollment.ownerId) || !enrollment.ownerId
    ? options.owners
    : [...options.owners, { id: enrollment.ownerId, name: enrollment.ownerName ?? "Current owner" }];

  return (
    <FormOverlay
      drawer
      form={form}
      title="Edit enrollment"
      description={`${enrollment.number}, ${enrollment.companyName}`}
      submitLabel="Save changes"
      onClose={onClose}
      onSubmit={() => form.submit((input) => updateEnrollment(enrollment.id, input), onSaved)}
    >
      {locked ? (
        <div style={{ marginBottom: 16 }}>
          <Note icon="lock">Research has started, so the facility, scheme and paying party are fixed.</Note>
        </div>
      ) : null}
      <Section>
        <SelectInput
          form={form}
          name="facilityId"
          label="Facility"
          span={12}
          required
          disabled={locked}
          placeholder={null}
          options={facilities.map((facility) => ({ value: facility.id, label: facility.name }))}
        />
        <SelectInput
          form={form}
          name="schemeCode"
          label="Scheme"
          required
          disabled={locked}
          placeholder={null}
          options={schemes.map((scheme) => ({ value: scheme.code, label: scheme.name }))}
        />
        <SelectInput
          form={form}
          name="payingCompanyId"
          label="Paying party"
          required
          disabled={locked}
          placeholder={null}
          options={payers.map((company) => ({
            value: company.id,
            label: `${company.legalName} (${company.id === enrollment.companyId ? "the client" : "brand"})`,
          }))}
        />
        <SelectInput form={form} name="ownerId" label="Owner" required options={owners.map((owner) => ({ value: owner.id, label: owner.name }))} />
        <SelectInput
          form={form}
          name="source"
          label="Came from"
          required
          placeholder={null}
          options={Object.entries(SOURCE_LABELS).map(([value, label]) => ({ value, label }))}
        />
        <TextArea form={form} name="scopeNotes" label="Scope notes" optional rows={3} />
      </Section>
    </FormOverlay>
  );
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
