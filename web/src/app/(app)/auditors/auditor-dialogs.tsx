"use client";

import { FileInput, FormOverlay, Section, SelectInput, TextInput, useFormModel } from "@/components/fields";
import { ConfirmBox, useToast } from "@/components/overlay";
import type { AuditorOptions, CvEntry, CvKind, Qualification } from "@/lib/auditor-types";
import { addDates, addPastAudit, endEngagement, removeCv, removeQualification, saveCv, saveQualification } from "./actions";
import {
  CV,
  FILE_HELP,
  blankCv,
  checkCv,
  checkDates,
  checkPastAudit,
  checkQualification,
  cvHeadline,
  cvLine,
  cvRow,
  type CvRow,
  type LeaveValues,
  type PastAuditValues,
  type QualificationRow,
} from "./auditor-model";

type Person = { id: string; fullName: string };
type Saved = (message: string) => void;

/** Adds a scheme qualification, or changes one. A new one needs its proof (SRS FR-ADR-02). */
export function QualificationForm({
  auditor,
  qualification,
  options,
  onClose,
  onSaved,
}: {
  auditor: Person;
  qualification?: Qualification;
  options: AuditorOptions;
  onClose: () => void;
  onSaved: Saved;
}) {
  const form = useFormModel<QualificationRow>(
    {
      schemeCode: qualification?.schemeCode ?? "",
      registrationNumber: qualification?.registrationNumber ?? "",
      validFrom: qualification?.validFrom ?? "",
      validTo: qualification?.validTo ?? "",
      file: null,
    },
    (values) => {
      const errors = checkQualification(values);
      if (!values.file && !qualification?.proofFileName) errors.file = "Choose the proof document.";
      return errors;
    },
  );
  // A scheme that is no longer on offer stays in the list for a qualification that already names it.
  const schemes = options.schemes.some((scheme) => scheme.code === qualification?.schemeCode) || !qualification
    ? options.schemes
    : [...options.schemes, { code: qualification.schemeCode, name: qualification.schemeName }];

  function data(values: QualificationRow): FormData {
    const body = new FormData();
    body.set("schemeCode", values.schemeCode);
    body.set("registrationNumber", values.registrationNumber.trim());
    body.set("validFrom", values.validFrom);
    body.set("validTo", values.validTo);
    if (values.file) body.set("file", values.file);
    return body;
  }

  return (
    <FormOverlay
      form={form}
      title={qualification ? "Edit qualification" : "Add qualification"}
      description={auditor.fullName}
      submitLabel="Save qualification"
      onClose={onClose}
      onSubmit={() => form.submit((values) => saveQualification(auditor.id, qualification?.id ?? null, data(values)), onSaved)}
    >
      <Section>
        <SelectInput form={form} name="schemeCode" label="Scheme" required options={schemes.map((scheme) => ({ value: scheme.code, label: scheme.name }))} />
        <TextInput form={form} name="registrationNumber" label="Registration number" required upper />
        <TextInput form={form} name="validFrom" type="date" label="Valid from" required />
        <TextInput form={form} name="validTo" type="date" label="Valid to" required min={form.values.validFrom || undefined} />
        <FileInput form={form} name="file" label="Proof document" required={!qualification?.proofFileName} help={FILE_HELP} current={qualification?.proofFileName ?? undefined} />
      </Section>
    </FormOverlay>
  );
}

/** Adds one entry to a part of the CV, or changes one. */
export function CvForm({
  auditor,
  kind,
  entry,
  options,
  onClose,
  onSaved,
}: {
  auditor: Person;
  kind: CvKind;
  entry?: CvEntry;
  options: AuditorOptions;
  onClose: () => void;
  onSaved: Saved;
}) {
  const part = CV[kind];
  const thisYear = Number(options.today.slice(0, 4));
  const form = useFormModel<CvRow>(entry ? cvRow(entry) : blankCv(), (values) => checkCv(kind, values, thisYear));

  function data(values: CvRow): FormData {
    const body = new FormData();
    body.set("payload", JSON.stringify(cvLine(kind, values, null)));
    if (values.file) body.set("file", values.file);
    return body;
  }

  return (
    <FormOverlay
      form={form}
      title={entry ? `Edit ${part.title.toLowerCase()}` : part.add}
      description={auditor.fullName}
      submitLabel="Save"
      onClose={onClose}
      onSubmit={() => form.submit((values) => saveCv(auditor.id, entry?.id ?? null, data(values)), onSaved)}
    >
      <Section>
        {part.fields.map((field) =>
          field.input === "select" ? (
            <SelectInput key={field.key} form={form} name={field.key} label={field.label} required={Boolean(field.required)} options={options.educationLevels} />
          ) : (
            <TextInput
              key={field.key}
              form={form}
              name={field.key}
              label={field.label}
              type={field.input === "date" ? "date" : "text"}
              numeric={field.input === "year" || field.input === "number"}
              required={Boolean(field.required)}
              optional={!field.required}
            />
          ),
        )}
        <FileInput form={form} name="file" label={part.fileLabel} optional help={FILE_HELP} current={entry?.fileName ?? undefined} />
      </Section>
    </FormOverlay>
  );
}

export function RemoveCv({ auditor, entry, onClose }: { auditor: Person; entry: CvEntry; onClose: () => void }) {
  const toast = useToast();
  return (
    <ConfirmBox
      title="Remove this entry?"
      description={cvHeadline(entry)[0]}
      confirmLabel="Remove"
      danger
      onClose={onClose}
      onConfirm={async () => {
        const result = await removeCv(auditor.id, entry.id);
        onClose();
        toast(result.ok ? result.message : result.error, !result.ok);
      }}
    />
  );
}

/** An audit the person did before joining the pool. It counts in their history. */
export function PastAuditForm({ auditor, options, onClose, onSaved }: { auditor: Person; options: AuditorOptions; onClose: () => void; onSaved: Saved }) {
  const form = useFormModel<PastAuditValues>({ client: "", schemeCode: "", auditedOn: "", manDays: "", role: "", file: null }, (values) =>
    checkPastAudit(values, options.today),
  );

  function data(values: PastAuditValues): FormData {
    const body = new FormData();
    body.set("client", values.client.trim());
    body.set("schemeCode", values.schemeCode);
    body.set("auditedOn", values.auditedOn);
    body.set("manDays", values.manDays.trim());
    body.set("role", values.role);
    if (values.file) body.set("file", values.file);
    return body;
  }

  return (
    <FormOverlay
      form={form}
      title="Add earlier audit"
      description="Work done before joining"
      submitLabel="Add audit"
      onClose={onClose}
      onSubmit={() => form.submit((values) => addPastAudit(auditor.id, data(values)), onSaved)}
    >
      <Section>
        <TextInput form={form} name="client" label="Client and place" required span={12} />
        <SelectInput form={form} name="schemeCode" label="Scheme" required options={options.schemes.map((scheme) => ({ value: scheme.code, label: scheme.name }))} />
        <TextInput form={form} name="auditedOn" type="date" label="Audit date" required max={options.today} />
        <TextInput form={form} name="manDays" label="Man-days" required numeric />
        <SelectInput form={form} name="role" label="Role" required options={options.pastAuditRoles} />
        <FileInput form={form} name="file" label="Proof" optional help={FILE_HELP} />
      </Section>
    </FormOverlay>
  );
}

/** Leave, or the days an external auditor has said they can work. */
export function DatesForm({
  auditor,
  kind,
  options,
  mine,
  onClose,
  onSaved,
}: {
  auditor: Person;
  kind: "Leave" | "Available";
  options: AuditorOptions;
  /** The auditor is adding their own dates. */
  mine?: boolean;
  onClose: () => void;
  onSaved: Saved;
}) {
  const leave = kind === "Leave";
  const title = mine ? (leave ? "Add days off" : "Add available dates") : leave ? "Add leave" : "Add availability";
  const form = useFormModel<LeaveValues>({ label: "", from: "", to: "" }, (values) => checkDates(values, leave));
  return (
    <FormOverlay
      form={form}
      title={title}
      description={mine ? undefined : auditor.fullName}
      submitLabel={mine ? "Add dates" : title}
      onClose={onClose}
      onSubmit={() => form.submit((values) => addDates(auditor.id, kind, values), onSaved)}
    >
      <Section>
        <TextInput form={form} name="from" type="date" label="First day" required />
        <TextInput form={form} name="to" type="date" label="Last day" required min={form.values.from || undefined} />
        {leave ? <SelectInput form={form} name="label" label={mine ? "Reason" : "Type"} required span={12} options={options.leaveTypes} /> : null}
      </Section>
    </FormOverlay>
  );
}

/** Stops offers to this person. Past work is kept. */
export function EndEngagement({ auditor, onClose, onDone }: { auditor: Person; onClose: () => void; onDone?: () => void }) {
  const toast = useToast();
  return (
    <ConfirmBox
      title={`End ${auditor.fullName}\u2019s engagement?`}
      description="Sign-in stops at once. Past audits and payments are kept."
      reasonLabel="Reason"
      confirmLabel="End engagement"
      danger
      onClose={onClose}
      onConfirm={async (reason) => {
        const result = await endEngagement(auditor.id, reason);
        onClose();
        toast(result.ok ? result.message : result.error, !result.ok);
        if (result.ok) onDone?.();
      }}
    />
  );
}

export function RemoveQualification({ auditor, qualification, onClose }: { auditor: Person; qualification: Qualification; onClose: () => void }) {
  const toast = useToast();
  return (
    <ConfirmBox
      title="Remove this qualification?"
      description={`${auditor.fullName} will not be eligible for ${qualification.schemeName} audits.`}
      confirmLabel="Remove"
      danger
      onClose={onClose}
      onConfirm={async () => {
        const result = await removeQualification(auditor.id, qualification.id);
        onClose();
        toast(result.ok ? result.message : result.error, !result.ok);
      }}
    />
  );
}
