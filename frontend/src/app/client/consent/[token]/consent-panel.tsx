"use client";

import { useState } from "react";
import { RadioCards, Section, TextArea, useFormModel } from "@/components/fields";
import { ConfirmBox, Toasts, useToast } from "@/components/overlay";
import { Button, Note, Panel, Pill } from "@/components/ui";
import type { ClientConsentPage } from "@/lib/admin-types";
import { CONSENT_LABELS, type Consent } from "@/lib/client-types";
import { formatDate } from "@/lib/format";
import { sendMyRequest, withdrawMyConsent } from "./actions";

const TYPES = [
  { value: "Access", label: "Send me a copy", sub: "Of the data you hold about me" },
  { value: "Correction", label: "Correct my details", sub: "Something is wrong or out of date" },
  { value: "Deletion", label: "Erase my data", sub: "Except what the law requires you to keep" },
];

function RequestForm({ token }: { token: string }) {
  const [receipt, setReceipt] = useState<string | null>(null);
  const form = useFormModel({ type: "", details: "" }, (values) => ({
    ...(values.type ? {} : { type: "Choose what you would like us to do." }),
    ...(values.details.trim() ? {} : { details: "Tell us what you need." }),
  }));
  if (receipt) return <Note kind="ok">{receipt}</Note>;
  return (
    <form
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        void form.submit((values) => sendMyRequest(token, values), setReceipt);
      }}
    >
      <div className="stack">
        {form.error ? <Note kind="bad">{form.error}</Note> : null}
        <Section>
          <RadioCards form={form} name="type" label="What would you like us to do?" required options={TYPES} />
          <TextArea form={form} name="details" label="Details" required span={12} />
        </Section>
        <div>
          <Button kind="p" type="submit" disabled={form.busy}>
            {form.busy ? "Sending" : "Send request"}
          </Button>
        </div>
      </div>
    </form>
  );
}

function Panels({ token, page }: { token: string; page: ClientConsentPage }) {
  const toast = useToast();
  const [asking, setAsking] = useState<Consent | null>(null);
  return (
    <>
      <h1 style={{ marginBottom: 6 }}>Your consent</h1>
      <p className="soft" style={{ marginBottom: 16 }}>
        {page.subjectName}, {page.companyName}
      </p>
      <div className="stack">
        <Panel title="What you agreed to" description="You can withdraw any of these. The others stay in place.">
          <div className="stack t">
            {page.consents.map((consent) => (
              <div key={consent.id} className="row wrap">
                <div className="cell sp">
                  <b>{CONSENT_LABELS[consent.purpose]}</b>
                  <small>
                    Given on {formatDate(consent.grantedAt)}, privacy notice {consent.noticeVersion}
                    {consent.withdrawnAt ? `. Withdrawn on ${formatDate(consent.withdrawnAt)}` : ""}
                  </small>
                </div>
                {consent.withdrawnAt ? (
                  <Pill>Withdrawn</Pill>
                ) : (
                  <Button small onClick={() => setAsking(consent)}>
                    Withdraw
                  </Button>
                )}
              </div>
            ))}
            {page.consents.length ? null : <p className="muted">We hold no consent from you.</p>}
          </div>
        </Panel>
        <Panel title="Your data" description="We answer within 30 days. We may contact you first to check that it is you.">
          <RequestForm token={token} />
        </Panel>
      </div>
      {asking ? (
        <ConfirmBox
          danger
          title={`Withdraw consent for ${CONSENT_LABELS[asking.purpose].toLowerCase()}?`}
          description="We stop any new use of your data for this. What was already done stays valid."
          confirmLabel="Withdraw"
          onClose={() => setAsking(null)}
          onConfirm={async () => {
            const result = await withdrawMyConsent(token, asking.id);
            toast(result.ok ? result.message : result.error, !result.ok);
          }}
        />
      ) : null}
    </>
  );
}

/** What a person agreed to, and what they can ask of us, opened from their own link. */
export function ConsentPanel(props: { token: string; page: ClientConsentPage }) {
  return (
    <Toasts>
      <Panels {...props} />
    </Toasts>
  );
}
