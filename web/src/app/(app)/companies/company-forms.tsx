"use client";

import { useRouter } from "next/navigation";
import { Check, FileInput, FormOverlay, RadioCards, Section, SelectInput, TextInput, useFormModel } from "@/components/fields";
import { GSTIN } from "@/lib/checks";
import { ConfirmBox, Overlay, useToast } from "@/components/overlay";
import { Button } from "@/components/ui";
import type { ClientOptions, Company, CompanyListItem, Contact, KycDocument } from "@/lib/client-types";
import { downloadFile } from "@/lib/download";
import { todayIso } from "@/lib/format";
import {
  deactivateCompany,
  deleteCompany,
  deleteContact,
  deleteKycDocument,
  saveCompany,
  saveContact,
  saveKycDocument,
  verifyKycDocument,
  type CompanyInput,
  type ContactInput,
} from "./actions";

const PAN = /^[A-Z]{5}[0-9]{4}[A-Z]$/;
const MAX_FILE_BYTES = 10 * 1024 * 1024;
export const ENVIRONMENTAL_PERMIT = "Environmental permit";

/** What the company form needs of a company: the list row has all of it. */
type CompanyDetails = Omit<CompanyListItem, "facilityCount" | "kycExpiring">;

export type CompanyDialog =
  | { kind: "add" }
  | { kind: "edit"; company: CompanyDetails }
  | { kind: "delete"; company: CompanyDetails; facilityCount: number }
  | { kind: "contact"; company: Company; contact?: Contact }
  | { kind: "delete-contact"; company: Company; contact: Contact }
  | { kind: "kyc"; company: Company; document?: KycDocument }
  | { kind: "open-kyc"; company: Company; document: KycDocument }
  | { kind: "verify-kyc"; company: Company; document: KycDocument }
  | { kind: "delete-kyc"; company: Company; document: KycDocument };

export function CompanyDialogs({
  dialog,
  options,
  userId,
  canUpdate,
  onClose,
  afterDelete,
}: {
  dialog: CompanyDialog | null;
  options: ClientOptions;
  userId: string;
  canUpdate: boolean;
  onClose: () => void;
  afterDelete?: string;
}) {
  const toast = useToast();
  const router = useRouter();
  const saved = (message: string) => {
    onClose();
    toast(message);
  };
  const report = (result: { ok: true; message: string } | { ok: false; error: string }) => toast(result.ok ? result.message : result.error, !result.ok);

  switch (dialog?.kind) {
    case "add":
      return (
        <CompanyForm
          options={options}
          userId={userId}
          onClose={onClose}
          onSaved={(message, id) => {
            saved(message);
            router.push(`/companies/${id}`);
          }}
        />
      );
    case "edit":
      return <CompanyForm company={dialog.company} options={options} userId={userId} onClose={onClose} onSaved={saved} />;
    case "delete": {
      const { company, facilityCount } = dialog;
      if (facilityCount > 0) {
        return (
          <Overlay
            size="sm"
            title={`${company.tradeName} cannot be deleted`}
            onClose={onClose}
            footer={
              <>
                <Button onClick={onClose}>Close</Button>
                {canUpdate && company.status === "Active" ? (
                  <Button
                    kind="p"
                    onClick={async () => {
                      report(await deactivateCompany(company.id));
                      onClose();
                    }}
                  >
                    Mark as inactive
                  </Button>
                ) : null}
              </>
            }
          >
            <div className="bd">
              <p className="soft">
                It is linked to {facilityCount} {facilityCount === 1 ? "facility" : "facilities"}. Deleting it would break those records.
                {company.status === "Active" ? " Mark it as inactive to stop new work for it." : ""}
              </p>
            </div>
          </Overlay>
        );
      }
      return (
        <ConfirmBox
          title={`Delete ${company.tradeName}?`}
          description="The company, its contacts and its KYC documents will be removed. This cannot be undone."
          confirmLabel="Delete company"
          danger
          onClose={onClose}
          onConfirm={async () => {
            const result = await deleteCompany(company.id);
            report(result);
            if (result.ok && afterDelete) router.push(afterDelete);
          }}
        />
      );
    }
    case "contact":
      return <ContactForm company={dialog.company} contact={dialog.contact} options={options} onClose={onClose} onSaved={saved} />;
    case "delete-contact":
      return (
        <ConfirmBox
          title={`Delete ${dialog.contact.fullName}?`}
          description={`The contact is removed from ${dialog.company.tradeName}. This cannot be undone.`}
          confirmLabel="Delete contact"
          danger
          onClose={onClose}
          onConfirm={async () => report(await deleteContact(dialog.company.id, dialog.contact.id))}
        />
      );
    case "kyc":
      return <KycForm company={dialog.company} document={dialog.document} options={options} onClose={onClose} onSaved={saved} />;
    case "verify-kyc":
      return (
        <ConfirmBox
          title="Mark as verified?"
          description={`You have checked the ${dialog.document.type} of ${dialog.company.tradeName} against the original. Your name and the time are recorded.`}
          confirmLabel="Mark as verified"
          onClose={onClose}
          onConfirm={async () => report(await verifyKycDocument(dialog.company.id, dialog.document.id))}
        />
      );
    case "open-kyc":
      return (
        <ConfirmBox
          title={`Open ${dialog.document.type}`}
          description="KYC documents open with a reason. The view is recorded in the audit log."
          reasonLabel="Reason for opening"
          confirmLabel="Open document"
          onClose={onClose}
          onConfirm={async (reason) => {
            const message = await downloadKycFile(dialog.company.id, dialog.document, reason);
            toast(message ?? `${dialog.document.fileName} downloaded`, Boolean(message));
          }}
        />
      );
    case "delete-kyc":
      return (
        <ConfirmBox
          title={`Delete ${dialog.document.type}?`}
          description="The document and its file are removed. The reason is recorded in the audit log."
          reasonLabel="Reason for deleting"
          confirmLabel="Delete document"
          danger
          onClose={onClose}
          onConfirm={async (reason) => report(await deleteKycDocument(dialog.company.id, dialog.document.id, reason))}
        />
      );
    default:
      return null;
  }
}

/** Opens a KYC file with the reason given. Returns a message when it fails. */
export function downloadKycFile(companyId: string, document: KycDocument, reason: string): Promise<string | null> {
  return downloadFile(
    `/companies/${companyId}/kyc/${document.id}/open`,
    { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ reason }) },
    document.fileName,
  );
}

function CompanyForm({
  company,
  options,
  userId,
  onClose,
  onSaved,
}: {
  company?: CompanyDetails;
  options: ClientOptions;
  userId: string;
  onClose: () => void;
  onSaved: (message: string, id: string) => void;
}) {
  const form = useFormModel<CompanyInput>(
    {
      legalName: company?.legalName ?? "",
      tradeName: company?.tradeName ?? "",
      relationship: company?.relationship ?? "Factory",
      country: company?.country ?? "India",
      state: company?.state ?? "",
      city: company?.city ?? "",
      taxId: company?.taxId ?? "",
      website: company?.website ?? "",
      ownerId: company?.ownerId ?? (options.owners.some((owner) => owner.id === userId) ? userId : (options.owners[0]?.id ?? "")),
      status: company?.status ?? "Active",
      dataRegion: company?.dataRegion ?? "India",
      euTransferAllowed: company?.euTransferAllowed ?? false,
    },
    (values) => {
      const errors: Record<string, string> = {};
      if (values.country === "India" && values.taxId.trim() && !GSTIN.test(values.taxId.trim().toUpperCase())) {
        errors.taxId = "A GSTIN has 15 characters, like 33AABCN4821K1Z6.";
      }
      return errors;
    },
  );
  const { values } = form;
  const inIndia = values.country === "India";

  return (
    <FormOverlay
      drawer
      form={form}
      title={company ? "Edit company" : "Add company"}
      description={company ? company.tradeName : "The legal entity. Its facilities are added next."}
      submitLabel={company ? "Save changes" : "Add company"}
      onClose={onClose}
      onSubmit={() => form.submit((input) => saveCompany(company?.id ?? null, { ...input, taxId: input.taxId.trim().toUpperCase() }), onSaved)}
    >
      <Section title="Legal identity">
        <TextInput form={form} name="legalName" label="Legal name" span={12} required />
        <TextInput form={form} name="tradeName" label="Trade name" required />
        <SelectInput
          form={form}
          name="relationship"
          label="Relationship"
          required
          placeholder={null}
          options={[
            { value: "Factory", label: "Owns facilities we audit" },
            { value: "Brand", label: "Brand that pays for audits" },
          ]}
        />
        <SelectInput
          form={form}
          name="country"
          label="Country"
          required
          options={options.countries}
          onPick={(country) =>
            form.patch({
              country,
              // The country decides where the data belongs; a state only exists for India.
              dataRegion: options.euCountries.includes(country) ? "EuropeanUnion" : "India",
              state: country === "India" ? values.state : "",
            })
          }
        />
        {inIndia ? <SelectInput form={form} name="state" label="State" required options={options.indianStates} hint="Sets CGST and SGST, or IGST" /> : null}
        <TextInput form={form} name="city" label="City" required />
        <TextInput form={form} name="taxId" label="GSTIN or tax ID" required upper />
        <TextInput form={form} name="website" label="Website" optional placeholder="www.company.com" />
      </Section>
      <Section title="Account">
        <SelectInput form={form} name="ownerId" label="Account owner" required options={options.owners.map((owner) => ({ value: owner.id, label: owner.name }))} />
        <SelectInput form={form} name="status" label="Status" required placeholder={null} options={["Active", "Inactive"]} />
      </Section>
      <Section title="Data region">
        <RadioCards
          form={form}
          name="dataRegion"
          label="Data region"
          options={[
            { value: "India", label: "India", sub: "Live" },
            { value: "EuropeanUnion", label: "European Union", sub: "Not yet live" },
          ]}
        />
        {values.dataRegion === "EuropeanUnion" ? (
          <Check
            form={form}
            name="euTransferAllowed"
            label="The agreement allows transfer outside the EU"
            hint="Without this, the client cannot be enrolled until the EU region is live"
          />
        ) : null}
      </Section>
    </FormOverlay>
  );
}

function ContactForm({
  company,
  contact,
  options,
  onClose,
  onSaved,
}: {
  company: Company;
  contact?: Contact;
  options: ClientOptions;
  onClose: () => void;
  onSaved: (message: string) => void;
}) {
  const form = useFormModel<ContactInput>(
    { fullName: contact?.fullName ?? "", role: contact?.role ?? "", phone: contact?.phone ?? "", email: contact?.email ?? "", consent: Boolean(contact) },
    (values) => (values.consent ? {} : ({ consent: "Record consent before saving personal details." } as Record<string, string>)),
  );
  return (
    <FormOverlay
      form={form}
      title={contact ? "Edit contact" : "Add contact"}
      description={company.tradeName}
      submitLabel={contact ? "Save changes" : "Add contact"}
      onClose={onClose}
      onSubmit={() => form.submit((input) => saveContact(company.id, contact?.id ?? null, input), onSaved)}
    >
      <Section>
        <TextInput form={form} name="fullName" label="Full name" required />
        <SelectInput form={form} name="role" label="Role" required options={options.contactRoles} />
        <TextInput form={form} name="phone" label="Mobile number" type="tel" required hint={contact ? "Leave as it is to keep the saved number" : undefined} />
        <TextInput form={form} name="email" label="Email" type="email" required />
        <Check form={form} name="consent" label="Consent recorded for audit services" required hint={`Privacy notice ${options.privacyNoticeVersion}`} />
      </Section>
    </FormOverlay>
  );
}

type KycInput = { type: string; number: string; issuedOn: string; expiresOn: string; file: File | null };

function KycForm({
  company,
  document,
  options,
  onClose,
  onSaved,
}: {
  company: Company;
  document?: KycDocument;
  options: ClientOptions;
  onClose: () => void;
  onSaved: (message: string) => void;
}) {
  const today = todayIso();
  const form = useFormModel<KycInput>(
    { type: document?.type ?? "", number: document?.number ?? "", issuedOn: document?.issuedOn ?? "", expiresOn: document?.expiresOn ?? "", file: null },
    (values) => {
      const errors: Record<string, string> = {};
      const number = values.number.trim().toUpperCase();
      if (!values.type) errors.type = "Choose a document type.";
      if (!number) errors.number = "Enter the document number.";
      else if (values.type === "PAN" && number !== document?.number && !PAN.test(number)) errors.number = "A PAN has 10 characters, like AABCN4821K.";
      if (values.issuedOn && values.issuedOn > today) errors.issuedOn = "The issue date cannot be in the future.";
      if (values.type === ENVIRONMENTAL_PERMIT && !values.expiresOn) errors.expiresOn = "An environmental permit needs an expiry date.";
      else if (values.issuedOn && values.expiresOn && values.expiresOn <= values.issuedOn) errors.expiresOn = "The expiry date must be after the issue date.";
      if (!values.file && !document) errors.file = "Attach the scanned document.";
      else if (values.file && values.file.size > MAX_FILE_BYTES) errors.file = "The file must be 10 MB or smaller.";
      return errors;
    },
  );

  return (
    <FormOverlay
      form={form}
      title={document ? "Edit or replace document" : "Upload KYC document"}
      description={company.tradeName}
      submitLabel={document ? "Save changes" : "Upload document"}
      onClose={onClose}
      onSubmit={() =>
        form.submit((values) => {
          const data = new FormData();
          data.set("type", values.type);
          data.set("number", values.number.trim().toUpperCase());
          if (values.issuedOn) data.set("issuedOn", values.issuedOn);
          if (values.expiresOn) data.set("expiresOn", values.expiresOn);
          if (values.file) data.set("file", values.file);
          return saveKycDocument(company.id, document?.id ?? null, data);
        }, onSaved)
      }
    >
      <Section>
        <SelectInput form={form} name="type" label="Document type" span={12} required options={options.kycDocumentTypes} />
        <TextInput
          form={form}
          name="number"
          label="Document number"
          span={12}
          required
          upper
          hint={document ? "Encrypted when saved. Leave as it is to keep the saved number." : "Encrypted when saved"}
        />
        <TextInput form={form} name="issuedOn" label="Issue date" type="date" max={today} />
        <TextInput form={form} name="expiresOn" label="Expiry date" type="date" required={form.values.type === ENVIRONMENTAL_PERMIT} />
        <FileInput form={form} name="file" label="File" required={!document} help="PDF, JPG or PNG, up to 10 MB" current={document?.fileName} />
      </Section>
    </FormOverlay>
  );
}
