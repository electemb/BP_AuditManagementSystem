"use client";

import { useState } from "react";
import { DocumentLines } from "@/app/(app)/enrollments/new/application-wizard";
import { FacilitySections } from "@/app/(app)/facilities/facility-form";
import { blankFacility, type FacilityFields } from "@/app/(app)/facilities/facility-model";
import { Check, RadioCards, Section, SelectInput, TextArea, TextInput, narrowForm, useFormModel } from "@/components/fields";
import { StepForm } from "@/components/step-form";
import { Empty } from "@/components/ui";
import type { ClientEnrollmentForm } from "@/lib/client-types";
import { submitClientEnrollment } from "./actions";
import { CLIENT_STEPS, checkClientStep, clientFormData, clientStepOf, type ClientValues } from "./client-model";

export function Received({ number }: { number?: string }) {
  return (
    <div className="pn">
      <Empty
        icon="circle-check"
        title="Your application is with us"
        description={`${number ? `Your reference is ${number}. ` : ""}We review it and reply within a few working days. You can close this page.`}
      />
    </div>
  );
}

export function ClientEnrollmentFormScreen({ token, details, today }: { token: string; details: ClientEnrollmentForm; today: string }) {
  const [step, setStep] = useState(0);
  const [reference, setReference] = useState<string | null>(null);
  const form = useFormModel<ClientValues>({
    ...blankFacility([]),
    consentAudit: false,
    consentShare: false,
    consentMarketing: false,
    fullName: details.contactName,
    jobTitle: "",
    phone: "",
    email: details.email,
    legalName: "",
    tradeName: "",
    country: "India",
    state: "",
    taxId: "",
    documents: details.kycDocumentTypes.map((type) => ({ type, number: "", expiresOn: "", file: null, fixed: true })),
    schemeCode: details.schemes.some((scheme) => scheme.code === details.schemeCode) ? details.schemeCode : "",
    buyerName: "",
    reportNeededBy: "",
    notes: "",
  });
  const { values } = form;

  if (reference) {
    return <Received number={reference} />;
  }

  const submit = () =>
    form.submit(
      async (current) => {
        const result = await submitClientEnrollment(token, clientFormData(current));
        const fields = result.ok ? [] : Object.keys(result.fieldErrors ?? {});
        if (fields.length) setStep(Math.min(...fields.map(clientStepOf)));
        return result;
      },
      (_, number) => {
        setReference(number);
        window.scrollTo(0, 0);
      },
    );

  return (
    <StepForm
      form={form}
      steps={CLIENT_STEPS}
      step={step}
      onStep={setStep}
      check={(index, current) => checkClientStep(index, current, today)}
      submitLabel="Submit application"
      onCancel={() => window.location.reload()}
      onSubmit={submit}
    >
      {step === 0 ? (
        <>
          <Section title="Your consent" description="We ask before you enter any personal details.">
            <Check
              form={form}
              name="consentAudit"
              label="You may use my details and documents to arrange this audit"
              required
              hint={`Privacy notice ${details.privacyNoticeVersion}. You can withdraw at any time.`}
            />
            <Check form={form} name="consentShare" label="You may share the audit report with my buyer" />
            <Check form={form} name="consentMarketing" label="You may send me news about your services" />
          </Section>
          <Section title="About you">
            <TextInput form={form} name="fullName" label="Your name" required />
            <TextInput form={form} name="jobTitle" label="Your job title" required />
            <TextInput form={form} name="phone" type="tel" label="Mobile number" required placeholder="+91 98765 43210" />
            <TextInput form={form} name="email" type="email" label="Email" required />
          </Section>
        </>
      ) : null}
      {step === 1 ? (
        <>
          <Section title="Company">
            <TextInput form={form} name="legalName" label="Legal name" required />
            <TextInput form={form} name="tradeName" label="Trade name" optional />
            <SelectInput form={form} name="country" label="Country" required options={details.countries} />
            {values.country === "India" ? <SelectInput form={form} name="state" label="State" required options={details.indianStates} /> : null}
            <TextInput form={form} name="taxId" label="GSTIN or tax ID" required upper />
          </Section>
          <FacilitySections form={narrowForm<FacilityFields, ClientValues>(form)} options={details} schemes={[]} parts={["location"]} />
        </>
      ) : null}
      {step === 2 ? (
        <Section title="Documents" description="PDF, JPG or PNG, up to 10 MB each. Add the ones you have; we will ask for the rest.">
          <DocumentLines form={form} types={details.kycDocumentTypes} />
        </Section>
      ) : null}
      {step === 3 ? (
        <Section title="The audit you need">
          <RadioCards
            form={form}
            name="schemeCode"
            label="Audit scheme"
            required
            options={details.schemes.map((scheme) => ({ value: scheme.code, label: scheme.name, sub: scheme.portalName }))}
          />
          <TextInput form={form} name="buyerName" label="Buyer or brand asking for it" optional />
          <TextInput form={form} name="reportNeededBy" type="date" label="Report needed by" optional min={today} />
          <TextArea form={form} name="notes" label="Anything we should know" optional />
        </Section>
      ) : null}
    </StepForm>
  );
}
