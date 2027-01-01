"use client";

import { useState } from "react";
import { Tabs } from "@/components/data";
import { FormOverlay, MultiSelect, Section, SelectInput, TextArea, TextInput, useFormModel } from "@/components/fields";
import { useToast } from "@/components/overlay";
import { Button, DescriptionList, Empty, LinkButton, Note, PageHead, Panel, Pill } from "@/components/ui";
import type { Auditor, AuditorOptions } from "@/lib/auditor-types";
import { formatDate, moneyIn } from "@/lib/format";
import { EMPLOYMENT_LABELS, FEE_LABELS } from "../auditors/auditor-model";
import { AuditHistory, QualificationsAndCv } from "../auditors/auditor-record";
import { declareConflict, saveMyContact, type ConflictValues, type ContactValues } from "./actions";

type Tab = "profile" | "qualifications" | "history" | "documents";
type Saved = (message: string) => void;

const PHONE = /^\+?[0-9][0-9 ]{8,17}$/;

function ContactForm({ auditor, options, onClose, onSaved }: { auditor: Auditor; options: AuditorOptions; onClose: () => void; onSaved: Saved }) {
  const form = useFormModel<ContactValues>({ phone: auditor.phone, baseCity: auditor.baseCity, languages: [...auditor.languages] }, (values) => {
    const errors: Record<string, string> = {};
    if (!PHONE.test(values.phone.trim())) errors.phone = "Enter a mobile number like +91 98765 43210.";
    if (!values.baseCity) errors.baseCity = "Choose the base city.";
    if (!values.languages.length) errors.languages = "Choose at least one language.";
    return errors;
  });
  return (
    <FormOverlay form={form} title="Edit contact details" submitLabel="Save changes" onClose={onClose} onSubmit={() => form.submit(saveMyContact, onSaved)}>
      <Section>
        <TextInput form={form} name="phone" type="tel" label="Mobile number" required />
        <SelectInput form={form} name="baseCity" label="Base city" required options={options.cities} hint="Distance to facilities is measured from here" />
        <MultiSelect form={form} name="languages" label="Languages" required options={options.languages} />
      </Section>
    </FormOverlay>
  );
}

function ConflictForm({ auditor, options, onClose, onSaved }: { auditor: Auditor; options: AuditorOptions; onClose: () => void; onSaved: Saved }) {
  const declared = new Set(auditor.conflicts.map((conflict) => conflict.companyId));
  const form = useFormModel<ConflictValues>({ companyId: "", reason: "" }, (values) => {
    const errors: Record<string, string> = {};
    if (!values.companyId) errors.companyId = "Choose the company.";
    if (!values.reason.trim()) errors.reason = "Describe the connection.";
    return errors;
  });
  return (
    <FormOverlay
      form={form}
      title="Declare a conflict"
      description="You will not be offered audits for this company."
      submitLabel="Declare conflict"
      onClose={onClose}
      onSubmit={() => form.submit(declareConflict, onSaved)}
    >
      <Section>
        <SelectInput
          form={form}
          name="companyId"
          label="Company"
          required
          span={12}
          options={options.companies.filter((company) => !declared.has(company.id)).map((company) => ({ value: company.id, label: company.name }))}
        />
        <TextArea form={form} name="reason" label="What is the connection?" required rows={3} />
      </Section>
    </FormOverlay>
  );
}

/** The auditor's own record: how to reach them, what they are qualified for, what they have audited, and the code they work by. */
export function MyProfileScreen({ auditor, options }: { auditor: Auditor; options: AuditorOptions }) {
  const toast = useToast();
  const [tab, setTab] = useState<Tab>("profile");
  const [dialog, setDialog] = useState<"contact" | "conflict" | null>(null);
  const external = auditor.type === "External";
  const open = auditor.status !== "Ended";
  const saved: Saved = (message) => {
    setDialog(null);
    toast(message);
  };

  return (
    <>
      <PageHead
        title={auditor.fullName}
        description={
          <span className="row wrap" style={{ gap: 8 }}>
            <Pill>{EMPLOYMENT_LABELS[auditor.employment]}</Pill>
            {auditor.firmName ?? auditor.baseCity}
          </span>
        }
      />
      <Tabs<Tab>
        value={tab}
        onChange={setTab}
        tabs={[
          ["profile", "Profile"],
          ["qualifications", "Qualifications"],
          ["history", "Audit history", auditor.pastAudits.length],
          ["documents", "Code and documents"],
        ]}
      />
      <div className="stack">
        {tab === "profile" ? (
          <div className="cols">
            <div className="c6 stack">
              <Panel
                title="Contact"
                right={
                  open ? (
                    <Button small onClick={() => setDialog("contact")}>
                      Edit
                    </Button>
                  ) : null
                }
              >
                <DescriptionList
                  one
                  items={[
                    ["Mobile", auditor.phone],
                    ["Email", auditor.email],
                    ["Base city", auditor.baseCity],
                    ["Languages", auditor.languages.join(", ")],
                  ]}
                />
              </Panel>
              <Panel
                title="Conflicts of interest"
                raw
                right={
                  open ? (
                    <Button small onClick={() => setDialog("conflict")}>
                      Declare
                    </Button>
                  ) : null
                }
              >
                {auditor.conflicts.length ? (
                  <div className="li">
                    {auditor.conflicts.map((conflict) => (
                      <div key={conflict.id}>
                        <span className="cell">
                          <b>{conflict.companyName}</b>
                          <small>{conflict.reason}</small>
                        </span>
                      </div>
                    ))}
                  </div>
                ) : (
                  <Empty icon="shield-check" title="None declared" description="Tell us about any tie to a client." />
                )}
              </Panel>
            </div>
            <div className="c6 stack">
              <Panel title="Employment">
                <DescriptionList
                  one
                  items={[
                    ["Type", <Pill key="type">{EMPLOYMENT_LABELS[auditor.employment]}</Pill>],
                    ...(auditor.contractFrom && auditor.contractTo
                      ? ([["Contract period", `${formatDate(auditor.contractFrom)} to ${formatDate(auditor.contractTo)}`]] as [string, React.ReactNode][])
                      : []),
                    ...(auditor.firmName ? ([["Audit firm", auditor.firmName]] as [string, React.ReactNode][]) : []),
                    ["Since", formatDate(auditor.joinedOn)],
                  ]}
                />
              </Panel>
              {external && auditor.terms ? (
                <Panel title="Terms and bank">
                  <DescriptionList
                    one
                    items={[
                      ["Fee", `${moneyIn(auditor.terms.rate, auditor.terms.currency)} ${FEE_LABELS[auditor.terms.feeBasis].toLowerCase()}`],
                      ["Terms", auditor.onboarding?.terms ? "Signed" : "Not signed"],
                      ["Confidentiality agreement", auditor.onboarding?.nda ? "Signed" : "Not signed"],
                      ["Bank account", auditor.bank ? <span key="account" className="num">{auditor.bank.accountNumber}</span> : "Not on file"],
                      ["IFSC", auditor.bank?.ifsc || "Not on file"],
                    ]}
                  />
                </Panel>
              ) : null}
              <Panel title="Security">
                <div className="row">
                  <span className="sp">Password and two-factor sign-in</span>
                  <LinkButton small href="/account">
                    Manage
                  </LinkButton>
                </div>
              </Panel>
            </div>
          </div>
        ) : null}

        {tab === "qualifications" ? <QualificationsAndCv auditor={auditor} options={options} canAdd={open} canChange={false} mine /> : null}

        {tab === "history" ? <AuditHistory auditor={auditor} options={options} canAdd={open} /> : null}

        {tab === "documents" ? (
          <div className="cols">
            <div className="c6">
              <Panel
                title="Code of conduct"
                footer={
                  <LinkButton href="/code-of-conduct" kind={auditor.conductAcceptedAt ? undefined : "p"}>
                    {auditor.conductAcceptedAt ? "Read the code" : "Read and accept"}
                  </LinkButton>
                }
              >
                {auditor.conductAcceptedAt ? (
                  <p className="soft">You accepted the version in force on {formatDate(auditor.conductAcceptedAt)}.</p>
                ) : (
                  <Note kind="warn">You have not accepted the version in force. New offers wait until you do.</Note>
                )}
              </Panel>
            </div>
          </div>
        ) : null}
      </div>

      {dialog === "contact" ? <ContactForm auditor={auditor} options={options} onClose={() => setDialog(null)} onSaved={saved} /> : null}
      {dialog === "conflict" ? <ConflictForm auditor={auditor} options={options} onClose={() => setDialog(null)} onSaved={saved} /> : null}
    </>
  );
}
