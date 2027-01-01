"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { Check, FileInput, LineFile, Lines, MultiSelect, RadioCards, Section, SelectInput, TextInput, useFormModel, type LineColumn } from "@/components/fields";
import { useToast } from "@/components/overlay";
import { StepForm } from "@/components/step-form";
import { Note, PageHead } from "@/components/ui";
import type { Auditor, AuditorOptions } from "@/lib/auditor-types";
import { saveAuditor } from "./actions";
import {
  FEE_LABELS,
  FILE_HELP,
  STEPS,
  auditorFormData,
  auditorValues,
  blankQualification,
  checkStep,
  stepOf,
  type AuditorValues,
  type ConflictRow,
  type QualificationRow,
} from "./auditor-model";

/** Adds an auditor or changes one: profile, qualifications, terms and KYC, conflicts (SRS FR-ADR-01 to 05). */
export function AuditorForm({ auditor, options }: { auditor?: Auditor; options: AuditorOptions }) {
  const router = useRouter();
  const toast = useToast();
  const [step, setStep] = useState(0);
  const form = useFormModel<AuditorValues>(auditorValues(auditor, options));
  const { values } = form;
  const external = values.type === "External";
  const back = auditor ? `/auditors/${auditor.id}` : "/auditors";

  // Someone who may change the record but not see bank details leaves those on file alone.
  const bankOnFile = Boolean(auditor?.onboarding?.bank);
  const panOnFile = Boolean(auditor?.terms?.panOnFile);
  const seesBank = !auditor || auditor.maySeeBank;
  const keepsBank = !seesBank && bankOnFile;
  const keepsPan = !seesBank && panOnFile;
  const onFile = { pan: panOnFile, account: bankOnFile };

  const check = (index: number, current: AuditorValues) => {
    const errors = checkStep(index, current, onFile);
    if (keepsBank) for (const key of ["bankName", "ifsc", "accountNumber"]) delete errors[key];
    return errors;
  };

  // A firm that has since ended stays in the list for an auditor who already belongs to it.
  const firms =
    auditor?.firmId && auditor.firmName && !options.firms.some((firm) => firm.id === auditor.firmId)
      ? [...options.firms, { id: auditor.firmId, name: auditor.firmName, city: "contract ended" }]
      : options.firms;
  const schemes = [
    ...options.schemes,
    ...(auditor?.qualifications ?? [])
      .filter((item, index, all) => !options.schemes.some((scheme) => scheme.code === item.schemeCode) && all.findIndex((other) => other.schemeCode === item.schemeCode) === index)
      .map((item) => ({ code: item.schemeCode, name: item.schemeName })),
  ];

  const submit = () =>
    form.submit(
      async (current) => {
        const result = await saveAuditor(auditor?.id ?? null, auditorFormData(current));
        // Show a mistake the server found on the step it belongs to.
        const fields = result.ok ? [] : Object.keys(result.fieldErrors ?? {});
        if (fields.length) setStep(Math.min(...fields.map(stepOf)));
        return result;
      },
      (message, id) => {
        toast(message);
        router.push(`/auditors/${id}`);
      },
    );

  const qualificationColumns: LineColumn<QualificationRow>[] = [
    {
      key: "schemeCode",
      label: "Scheme",
      required: true,
      width: "20%",
      cell: (row, set, label, invalid) => (
        <select className="in" aria-label={label} aria-invalid={invalid || undefined} value={row.schemeCode} onChange={(event) => set({ schemeCode: event.target.value })}>
          <option value="">Select</option>
          {schemes.map((scheme) => (
            <option key={scheme.code} value={scheme.code}>
              {scheme.name}
            </option>
          ))}
        </select>
      ),
    },
    {
      key: "registrationNumber",
      label: "Registration number",
      required: true,
      cell: (row, set, label, invalid) => (
        <input
          className="in num"
          aria-label={label}
          aria-invalid={invalid || undefined}
          autoComplete="off"
          style={{ textTransform: "uppercase" }}
          value={row.registrationNumber}
          onChange={(event) => set({ registrationNumber: event.target.value })}
        />
      ),
    },
    {
      key: "validFrom",
      label: "Valid from",
      required: true,
      width: "16%",
      cell: (row, set, label, invalid) => (
        <input className="in num" type="date" aria-label={label} aria-invalid={invalid || undefined} value={row.validFrom} onChange={(event) => set({ validFrom: event.target.value })} />
      ),
    },
    {
      key: "validTo",
      label: "Valid to",
      required: true,
      width: "16%",
      cell: (row, set, label, invalid) => (
        <input className="in num" type="date" aria-label={label} aria-invalid={invalid || undefined} value={row.validTo} onChange={(event) => set({ validTo: event.target.value })} />
      ),
    },
    {
      key: "file",
      label: "Proof",
      width: "26%",
      cell: (row, set, label, invalid) => (
        <div>
          <LineFile file={row.file} label={label} invalid={invalid} onPick={(file) => set({ file })} />
          {row.proofFileName && !row.file ? <small className="muted">On file: {row.proofFileName}</small> : null}
        </div>
      ),
    },
  ];

  const conflictColumns: LineColumn<ConflictRow>[] = [
    {
      key: "companyId",
      label: "Company",
      required: true,
      width: "45%",
      cell: (row, set, label, invalid) => (
        <select className="in" aria-label={label} aria-invalid={invalid || undefined} value={row.companyId} onChange={(event) => set({ companyId: event.target.value })}>
          <option value="">Select</option>
          {options.companies.map((company) => (
            <option key={company.id} value={company.id}>
              {company.name}
            </option>
          ))}
        </select>
      ),
    },
    {
      key: "reason",
      label: "Reason",
      required: true,
      cell: (row, set, label, invalid) => (
        <input className="in" aria-label={label} aria-invalid={invalid || undefined} autoComplete="off" value={row.reason} onChange={(event) => set({ reason: event.target.value })} />
      ),
    },
  ];

  return (
    <>
      <PageHead
        title={auditor ? `Edit ${auditor.fullName}` : "Add auditor"}
        crumbs={auditor ? [["Auditor pool", "/auditors"], [auditor.fullName, back]] : [["Auditor pool", "/auditors"]]}
      />
      <StepForm form={form} steps={STEPS} step={step} onStep={setStep} check={check} submitLabel={auditor ? "Save changes" : "Add auditor"} onCancel={() => router.push(back)} onSubmit={submit}>
        {step === 0 ? (
          <>
            <Section title="Engagement">
              <RadioCards
                form={form}
                name="type"
                label="Engagement type"
                options={[
                  { value: "Internal", label: "Internal", sub: "Employee of the consultancy" },
                  { value: "External", label: "External", sub: "Freelance or from an audit firm" },
                ]}
              />
              {external ? (
                <SelectInput
                  form={form}
                  name="firmId"
                  label="Audit firm"
                  placeholder="Freelance, no firm"
                  options={firms.map((firm) => ({ value: firm.id, label: `${firm.name}, ${firm.city}` }))}
                />
              ) : null}
            </Section>
            <Section title="Personal details">
              <TextInput form={form} name="fullName" label="Full name" required />
              <SelectInput form={form} name="baseCity" label="Base city" required options={options.cities} hint="Distance to facilities is measured from here" />
              <TextInput form={form} name="phone" type="tel" label="Mobile number" required placeholder="+91 98765 43210" />
              <TextInput form={form} name="email" type="email" label="Email" required />
              <MultiSelect form={form} name="languages" label="Languages" required span={6} options={options.languages} />
              <MultiSelect form={form} name="regions" label="Regions covered" required span={6} options={options.regions} />
            </Section>
          </>
        ) : null}
        {step === 1 ? (
          <Section title="Scheme qualifications" description="An auditor is offered work only on schemes where the qualification covers the audit date.">
            <Lines<AuditorValues, QualificationRow> form={form} name="qualifications" columns={qualificationColumns} addLabel="Add qualification" blank={blankQualification} />
          </Section>
        ) : null}
        {step === 2 ? (
          <>
            <Section title="Fee">
              {external ? (
                <SelectInput
                  form={form}
                  name="feeBasis"
                  label="Fee basis"
                  required
                  placeholder={null}
                  options={Object.entries(FEE_LABELS).map(([value, label]) => ({ value, label }))}
                />
              ) : null}
              <TextInput
                form={form}
                name="rate"
                label="Rate"
                required
                numeric
                prefix={"\u20B9"}
                hint={external ? "Fixed on each offer when it is accepted" : "Man-day cost, used in utilisation reports"}
              />
              {external ? (
                <>
                  <TextInput form={form} name="rateValidFrom" type="date" label="Rate valid from" optional />
                  <TextInput form={form} name="rateValidTo" type="date" label="Rate valid to" optional min={values.rateValidFrom || undefined} />
                </>
              ) : null}
            </Section>
            {external ? (
              <>
                <Section title="Onboarding documents" description="No offers can be sent until all four are complete.">
                  {keepsPan ? null : (
                    <TextInput
                      form={form}
                      name="pan"
                      label="PAN"
                      required={!panOnFile}
                      upper
                      hint={panOnFile ? "Leave blank to keep the current number" : "Encrypted when saved"}
                    />
                  )}
                  <FileInput form={form} name="idFile" label="ID document" optional help={FILE_HELP} current={auditor?.terms?.idFileName ?? undefined} />
                  <Check form={form} name="kycVerified" label="KYC verified" switchLook />
                  <Check form={form} name="termsSigned" label="Terms signed" switchLook />
                  <Check form={form} name="ndaSigned" label="Confidentiality agreement signed" switchLook />
                </Section>
                <Section title="Bank details">
                  {keepsBank ? (
                    <div className="f s12">
                      <Note>The bank details{keepsPan ? " and the PAN" : ""} on file are kept as they are. Operations and Finance can see them.</Note>
                    </div>
                  ) : (
                    <>
                      <TextInput form={form} name="bankName" label="Bank name" required />
                      <TextInput form={form} name="ifsc" label="IFSC" required upper />
                      <TextInput
                        form={form}
                        name="accountNumber"
                        label="Account number"
                        required={!bankOnFile}
                        numeric
                        hint={bankOnFile ? "Leave blank to keep the current number" : "9 to 18 digits, encrypted when saved"}
                      />
                    </>
                  )}
                </Section>
              </>
            ) : (
              <Section title="Onboarding documents">
                <div className="f s12">
                  <Note>Employees need no KYC, terms or bank details here.</Note>
                </div>
              </Section>
            )}
          </>
        ) : null}
        {step === 3 ? (
          <Section title="Conflicts of interest" description="Companies this auditor must not audit.">
            <Lines<AuditorValues, ConflictRow>
              form={form}
              name="conflicts"
              columns={conflictColumns}
              addLabel="Add conflict"
              none="No conflicts declared."
              blank={() => ({ companyId: "", reason: "" })}
            />
          </Section>
        ) : null}
      </StepForm>
    </>
  );
}
