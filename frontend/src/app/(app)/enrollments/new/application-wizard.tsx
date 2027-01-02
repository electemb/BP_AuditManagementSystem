"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import {
  Check,
  LineFile,
  Lines,
  RadioCards,
  Section,
  SelectInput,
  TextArea,
  TextInput,
  narrowForm,
  useFormModel,
  type FormModel,
  type LineColumn,
} from "@/components/fields";
import { useToast } from "@/components/overlay";
import { StepForm } from "@/components/step-form";
import { Button, DescriptionList, Note, PageHead } from "@/components/ui";
import type { ClientOptions, CompanyListItem, Facility, Lead } from "@/lib/client-types";
import { FacilitySections } from "../../facilities/facility-form";
import { blankFacility, type FacilityFields } from "../../facilities/facility-model";
import { createEnrollment } from "../actions";
import {
  FIXED_ROLES,
  STEPS,
  applicationFormData,
  checkStep,
  entersFacility,
  stepOf,
  type ApplicationValues,
  type ContactRow,
  type DocumentRow,
} from "../application-model";

type Props = {
  options: ClientOptions;
  companies: CompanyListItem[];
  facilities: Facility[];
  /** The lead being converted. What is already known about it is filled in. */
  lead?: Lead;
  /** Start from this client. */
  companyId?: string;
  /** Start from this facility of a client. */
  facilityId?: string;
  today: string;
};

/** Client, facility, people, consent, KYC and scheme in one application (SRS FR-ENR-01 to 06). */
export function ApplicationWizard({ options, companies, facilities, lead, companyId, facilityId, today }: Props) {
  const router = useRouter();
  const toast = useToast();
  const [step, setStep] = useState(0);
  const schemes = options.schemes.filter((scheme) => scheme.isLive);
  const clients = companies.filter((company) => company.relationship === "Factory");
  const brands = companies.filter((company) => company.relationship === "Brand");
  const startFacility = facilities.find((facility) => facility.id === facilityId);
  const startCompany = clients.find((company) => company.id === (startFacility?.companyId ?? companyId));

  const form = useFormModel<ApplicationValues>({
    ...blankFacility(schemes),
    city: lead?.city ?? "",
    workers: lead?.workers?.toString() ?? "",
    leadId: lead?.id ?? "",
    kind: lead ? "new" : "old",
    companyId: startCompany?.id ?? "",
    facilityId: startCompany && startFacility ? startFacility.id : "",
    facilityIsNew: false,
    legalName: "",
    tradeName: lead?.businessName ?? "",
    country: lead?.country ?? "India",
    state: "",
    taxId: "",
    euTransferAllowed: false,
    consentGivenBy: "",
    consentChannel: options.consentChannels[0] ?? "",
    consentAudit: false,
    consentShare: false,
    consentMarketing: false,
    contacts: FIXED_ROLES.map((role, index) => ({
      fullName: index === 0 ? (lead?.contactName ?? "") : "",
      role,
      phone: index === 0 ? (lead?.phone ?? "") : "",
      email: index === 0 ? (lead?.email ?? "") : "",
      fixed: true,
    })),
    payer: "self",
    brandId: "",
    documents: options.kycDocumentTypes.map((type) => ({ type, number: "", expiresOn: "", file: null, fixed: true })),
    schemeCode: schemes.some((scheme) => scheme.code === lead?.schemeCode) ? lead!.schemeCode! : "",
    preferredFrom: "",
    preferredTo: "",
    lastAuditOn: "",
    scopeNotes: "",
  });
  const { values } = form;
  const isNew = values.kind === "new";
  const company = clients.find((item) => item.id === values.companyId);
  const blocked = !isNew && company?.dataRegion === "EuropeanUnion" && !company.euTransferAllowed;

  const check = (index: number, current: ApplicationValues) => {
    const errors = checkStep(index, current, { companies, euCountries: options.euCountries, today });
    if (index === 0 && blocked) errors.companyId = "This client cannot be enrolled without transfer permission.";
    return errors;
  };

  const submit = () =>
    form.submit(
      async (current) => {
        const result = await createEnrollment(applicationFormData(current));
        // Show a mistake the server found on the step it belongs to.
        const fields = result.ok ? [] : Object.keys(result.fieldErrors ?? {});
        if (fields.length) setStep(Math.min(...fields.map(stepOf)));
        return result;
      },
      (message, id) => {
        toast(message);
        router.push(`/enrollments/${id}`);
      },
    );

  return (
    <>
      <PageHead
        title="New enrollment"
        crumbs={[["Enrollments", "/enrollments"]]}
        description={lead ? `From the lead ${lead.businessName}. Details already known are filled in.` : "Client, facility, KYC and consent in one application."}
      />
      <StepForm
        form={form}
        steps={STEPS}
        step={step}
        onStep={setStep}
        check={check}
        submitLabel="Submit enrollment"
        onCancel={() => router.push(lead ? `/leads/${lead.id}` : "/enrollments")}
        onSubmit={submit}
      >
        {step === 0 ? (
          <>
            <ClientSection form={form} options={options} clients={clients} companies={companies} facilities={facilities} blocked={blocked} />
            {entersFacility(values) && (isNew || values.companyId) ? (
              <FacilitySections form={narrowForm<FacilityFields, ApplicationValues>(form)} options={options} schemes={schemes} />
            ) : null}
          </>
        ) : null}
        {step === 1 ? <PeopleSections form={form} options={options} brands={brands} existingClient={!isNew} /> : null}
        {step === 2 ? (
          <Section
            title="KYC documents"
            description="PDF, JPG or PNG, up to 10 MB each. Existing clients only need documents that have expired."
          >
            <DocumentLines form={form} types={options.kycDocumentTypes} withExpiry />
          </Section>
        ) : null}
        {step === 3 ? (
          <>
            <Section title="Scheme">
              <RadioCards
                form={form}
                name="schemeCode"
                label="Audit scheme"
                required
                options={schemes.map((scheme) => ({ value: scheme.code, label: scheme.name, sub: scheme.portalName }))}
              />
              <TextInput form={form} name="preferredFrom" type="date" label="Preferred from" optional min={today} />
              <TextInput form={form} name="preferredTo" type="date" label="Preferred to" optional min={values.preferredFrom || today} />
              <TextInput form={form} name="lastAuditOn" type="date" label="Last audit on this scheme" optional max={today} />
              <TextArea form={form} name="scopeNotes" label="Scope notes" optional placeholder="Shifts, buildings, contractors on site" />
            </Section>
            <Section title="Check before you submit">
              <div className="f s12">
                <DescriptionList
                  items={[
                    ["Client", isNew ? values.legalName : (company?.legalName ?? "")],
                    ["Facility", entersFacility(values) ? values.name : (facilities.find((facility) => facility.id === values.facilityId)?.name ?? "")],
                    ["Contacts", `${values.contacts.filter((row) => row.fullName.trim()).length} entered`],
                    ["Documents attached", `${values.documents.filter((row) => row.file).length} of ${values.documents.length}`],
                    [
                      "Consent",
                      values.consentAudit
                        ? ["Audit services", values.consentShare && "brand sharing", values.consentMarketing && "marketing"].filter(Boolean).join(", ")
                        : "Missing",
                    ],
                    ["Paid by", values.payer === "self" ? "The client" : (brands.find((brand) => brand.id === values.brandId)?.tradeName ?? "")],
                  ]}
                />
              </div>
            </Section>
          </>
        ) : null}
      </StepForm>
    </>
  );
}

function ClientSection({
  form,
  options,
  clients,
  companies,
  facilities,
  blocked,
}: {
  form: FormModel<ApplicationValues>;
  options: ClientOptions;
  clients: CompanyListItem[];
  companies: CompanyListItem[];
  facilities: Facility[];
  blocked: boolean;
}) {
  const toast = useToast();
  const { values } = form;
  const isNew = values.kind === "new";
  const inEu = options.euCountries.includes(values.country);
  const taxId = values.taxId.trim().toUpperCase();
  const duplicate = isNew && taxId ? companies.find((company) => company.taxId === taxId) : undefined;
  const sites = facilities.filter((facility) => facility.companyId === values.companyId);

  return (
    <Section title="Client">
      <RadioCards
        form={form}
        name="kind"
        label="Client"
        options={[
          { value: "old", label: "Existing client", sub: "Pick a company already on record" },
          { value: "new", label: "New client", sub: "Enter the legal details" },
        ]}
        onPick={(kind) => form.patch({ kind: kind as ApplicationValues["kind"], facilityId: "" })}
      />
      {isNew ? (
        <>
          <TextInput form={form} name="legalName" label="Legal name" required />
          <TextInput form={form} name="tradeName" label="Trade name" required />
          <SelectInput
            form={form}
            name="country"
            label="Country"
            required
            options={options.countries}
            onPick={(country) => form.patch({ country, euTransferAllowed: false })}
          />
          {values.country === "India" ? <SelectInput form={form} name="state" label="State" required options={options.indianStates} /> : null}
          <TextInput form={form} name="taxId" label="GSTIN or tax ID" required upper hint={values.country === "India" ? "15 characters" : undefined} />
          {duplicate ? (
            <div className="f s12">
              <Note kind="warn">
                <b>{duplicate.legalName}</b> already uses this GSTIN. One company can have several facilities.
                {duplicate.relationship === "Factory" ? (
                  <div style={{ marginTop: 8 }}>
                    <Button
                      small
                      kind="n"
                      onClick={() => {
                        form.patch({ kind: "old", companyId: duplicate.id, facilityId: "", facilityIsNew: true, legalName: "", taxId: "" });
                        toast(`Using ${duplicate.legalName}`);
                      }}
                    >
                      {`Add this facility to ${duplicate.tradeName}`}
                    </Button>
                  </div>
                ) : null}
              </Note>
            </div>
          ) : null}
          {inEu ? (
            <>
              <div className="f s12">
                <Note kind="bad">EU clients can be enrolled only if their agreement allows data transfer, until the EU region is live.</Note>
              </div>
              <Check form={form} name="euTransferAllowed" label="The agreement allows transfer outside the EU" required />
            </>
          ) : null}
        </>
      ) : (
        <>
          <SelectInput
            form={form}
            name="companyId"
            label="Company"
            required
            options={clients.map((item) => ({ value: item.id, label: item.tradeName }))}
            onPick={(companyId) => form.patch({ companyId, facilityId: "" })}
          />
          {values.facilityIsNew ? null : (
            <SelectInput
              form={form}
              name="facilityId"
              label="Facility"
              required
              placeholder="Select a facility"
              options={sites.map((facility) => ({ value: facility.id, label: facility.name }))}
            />
          )}
          {blocked ? (
            <div className="f s12">
              <Note kind="bad">
                This client&apos;s data belongs in the EU region, which is not live yet, and its agreement does not allow transfer outside the EU. Record the
                permission on the company before enrolling it.
              </Note>
            </div>
          ) : null}
          {values.companyId ? <Check form={form} name="facilityIsNew" label="The facility is not on record yet" /> : null}
        </>
      )}
    </Section>
  );
}

function PeopleSections({
  form,
  options,
  brands,
  existingClient,
}: {
  form: FormModel<ApplicationValues>;
  options: ClientOptions;
  brands: CompanyListItem[];
  existingClient: boolean;
}) {
  const columns: LineColumn<ContactRow>[] = [
    {
      key: "fullName",
      label: "Name",
      required: true,
      cell: (row, set, label, invalid) => (
        <input className="in" aria-label={label} aria-invalid={invalid || undefined} autoComplete="off" value={row.fullName} onChange={(event) => set({ fullName: event.target.value })} />
      ),
    },
    {
      key: "role",
      label: "Role",
      required: true,
      cell: (row, set, label, invalid) => (
        <select className="in" aria-label={label} aria-invalid={invalid || undefined} value={row.role} onChange={(event) => set({ role: event.target.value })}>
          <option value="">Select</option>
          {options.contactRoles.map((role) => (
            <option key={role}>{role}</option>
          ))}
        </select>
      ),
    },
    {
      key: "phone",
      label: "Mobile",
      required: true,
      cell: (row, set, label, invalid) => (
        <input
          className="in num"
          type="tel"
          aria-label={label}
          aria-invalid={invalid || undefined}
          autoComplete="off"
          placeholder="+91 98765 43210"
          value={row.phone}
          onChange={(event) => set({ phone: event.target.value })}
        />
      ),
    },
    {
      key: "email",
      label: "Email",
      required: true,
      cell: (row, set, label, invalid) => (
        <input className="in" type="email" aria-label={label} aria-invalid={invalid || undefined} autoComplete="off" value={row.email} onChange={(event) => set({ email: event.target.value })} />
      ),
    },
  ];

  return (
    <>
      <Section title="Consent" description="Record consent before entering personal details.">
        <TextInput form={form} name="consentGivenBy" label="Consent given by" required />
        <SelectInput form={form} name="consentChannel" label="How it was given" required placeholder={null} options={options.consentChannels} />
        <Check
          form={form}
          name="consentAudit"
          label="Audit services: contact details and KYC may be used to carry out this audit"
          required
          hint={`Privacy notice ${options.privacyNoticeVersion}, English. The time and device are recorded.`}
        />
        <Check form={form} name="consentShare" label="Share the audit report with the named brand" />
        <Check form={form} name="consentMarketing" label="Send marketing messages" />
      </Section>
      <Section
        title="Contacts"
        description={existingClient ? "This client's contacts are already on record. Fill in only the people who are new." : undefined}
      >
        <Lines<ApplicationValues, ContactRow>
          form={form}
          name="contacts"
          columns={columns}
          addLabel="Add contact"
          blank={() => ({ fullName: "", role: "", phone: "", email: "" })}
          fixed={(row) => Boolean(row.fixed)}
        />
      </Section>
      <Section title="Who pays">
        <RadioCards
          form={form}
          name="payer"
          label="Who pays"
          options={[
            { value: "self", label: "The client", sub: "Invoice goes to the company" },
            { value: "brand", label: "A brand", sub: "Invoice goes to the paying party" },
          ]}
        />
        {form.values.payer === "brand" ? (
          <SelectInput
            form={form}
            name="brandId"
            label="Paying brand"
            required
            options={brands.map((brand) => ({ value: brand.id, label: `${brand.legalName}, ${brand.country}` }))}
          />
        ) : null}
      </Section>
    </>
  );
}

/** The KYC rows of an application: one line per document, with its file. Used by the client's own form too. */
export function DocumentLines<T extends { documents: DocumentRow[] }>({
  form,
  types,
  withExpiry,
}: {
  form: FormModel<T>;
  types: string[];
  withExpiry?: boolean;
}) {
  const columns: LineColumn<DocumentRow>[] = [
    {
      key: "type",
      label: "Document",
      width: withExpiry ? "26%" : undefined,
      cell: (row, set, label, invalid) => (
        <select className="in" aria-label={label} aria-invalid={invalid || undefined} value={row.type} onChange={(event) => set({ type: event.target.value })}>
          <option value="">Select</option>
          {types.map((type) => (
            <option key={type}>{type}</option>
          ))}
        </select>
      ),
    },
    {
      key: "number",
      label: "Number",
      cell: (row, set, label, invalid) => (
        <input
          className="in num"
          aria-label={label}
          aria-invalid={invalid || undefined}
          autoComplete="off"
          placeholder="Document number"
          style={{ textTransform: "uppercase" }}
          value={row.number}
          onChange={(event) => set({ number: event.target.value })}
        />
      ),
    },
    ...(withExpiry
      ? [
          {
            key: "expiresOn",
            label: "Expiry date",
            width: "18%",
            cell: (row, set, label, invalid) => (
              <input className="in num" type="date" aria-label={label} aria-invalid={invalid || undefined} value={row.expiresOn} onChange={(event) => set({ expiresOn: event.target.value })} />
            ),
          } satisfies LineColumn<DocumentRow>,
        ]
      : []),
    {
      key: "file",
      label: "File",
      width: withExpiry ? "32%" : "38%",
      cell: (row, set, label, invalid) => <LineFile file={row.file} label={label} invalid={invalid} onPick={(file) => set({ file })} />,
    },
  ];
  return (
    <Lines<T, DocumentRow>
      form={form}
      name="documents"
      columns={columns}
      addLabel="Add another document"
      blank={() => ({ type: "", number: "", expiresOn: "", file: null })}
      fixed={(row) => Boolean(row.fixed)}
    />
  );
}
