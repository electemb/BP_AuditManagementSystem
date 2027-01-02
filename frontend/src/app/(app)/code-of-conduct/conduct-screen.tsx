"use client";

import Link from "next/link";
import { useState } from "react";
import { Check, FormOverlay, Lines, Section, TextInput, useFormModel, type LineColumn } from "@/components/fields";
import { useToast } from "@/components/overlay";
import { Avatar, Button, Note, PageHead, Panel, Pill } from "@/components/ui";
import type { Conduct } from "@/lib/auditor-types";
import { formatDate } from "@/lib/format";
import { EMPLOYMENT_LABELS } from "../auditors/auditor-model";
import { acceptConduct, publishConduct, remindPending } from "./actions";

/** The version the system starts with holds draft wording. */
const FIRST_VERSION = "1.0";

type SectionRow = { heading: string; text: string };
type PublishValues = { version: string; sections: SectionRow[] };
type AcceptValues = { fullName: string; agreed: boolean };

/** The next version number after one like 1.0. Anything else is left for the person to type. */
function nextVersion(current: string): string {
  return /^\d+(\.\d)?$/.test(current) ? ((Math.round(Number(current) * 10) + 1) / 10).toFixed(1) : "";
}

const SECTION_COLUMNS: LineColumn<SectionRow>[] = [
  {
    key: "heading",
    label: "Heading",
    required: true,
    width: "30%",
    cell: (row, set, label, invalid) => (
      <input className="in" aria-label={label} aria-invalid={invalid || undefined} autoComplete="off" value={row.heading} onChange={(event) => set({ heading: event.target.value })} />
    ),
  },
  {
    key: "text",
    label: "Text",
    required: true,
    cell: (row, set, label, invalid) => (
      <textarea className="ta" rows={4} aria-label={label} aria-invalid={invalid || undefined} value={row.text} onChange={(event) => set({ text: event.target.value })} />
    ),
  },
];

function PublishForm({ conduct, onClose, onSaved }: { conduct: Conduct; onClose: () => void; onSaved: (message: string) => void }) {
  const form = useFormModel<PublishValues>({ version: nextVersion(conduct.version), sections: conduct.sections.map((section) => ({ ...section })) }, (values) => {
    const errors: Record<string, string> = {};
    if (!values.version.trim()) errors.version = "Enter the version.";
    else if (values.version.trim() === conduct.version) errors.version = "Use a new version number.";
    if (!values.sections.length) errors.sections = "Add at least one row.";
    values.sections.forEach((row, index) => {
      if (!row.heading.trim()) errors[`sections.${index}.heading`] = "Enter the heading.";
      if (!row.text.trim()) errors[`sections.${index}.text`] = "Enter the text.";
    });
    return errors;
  });
  return (
    <FormOverlay
      form={form}
      drawer
      size="lg"
      title="Publish new version"
      description="Every auditor must accept again. Offers pause until they do."
      submitLabel="Publish"
      onClose={onClose}
      onSubmit={() =>
        form.submit(
          (values) => publishConduct(values.version, values.sections.map((row) => ({ heading: row.heading.trim(), text: row.text.trim() }))),
          onSaved,
        )
      }
    >
      <Section>
        <TextInput form={form} name="version" label="Version" required span={12} />
      </Section>
      <Section title="Sections">
        <Lines<PublishValues, SectionRow> form={form} name="sections" columns={SECTION_COLUMNS} addLabel="Add section" blank={() => ({ heading: "", text: "" })} />
      </Section>
    </FormOverlay>
  );
}

function AcceptForm({ conduct, name, onClose, onSaved }: { conduct: Conduct; name: string; onClose: () => void; onSaved: (message: string) => void }) {
  const form = useFormModel<AcceptValues>({ fullName: "", agreed: false }, (values) => {
    const errors: Record<string, string> = {};
    if (!values.fullName.trim()) errors.fullName = "Type your full name.";
    else if (values.fullName.trim().toLowerCase() !== name.toLowerCase()) errors.fullName = `Type your name as ${name}.`;
    if (!values.agreed) errors.agreed = "Tick this to accept.";
    return errors;
  });
  return (
    <FormOverlay
      form={form}
      title="Accept the code of conduct"
      description={`Version ${conduct.version}`}
      submitLabel="Accept"
      onClose={onClose}
      onSubmit={() => form.submit((values) => acceptConduct(values.fullName, values.agreed), onSaved)}
    >
      <Section>
        <TextInput form={form} name="fullName" label="Type your full name" required span={12} />
        <Check form={form} name="agreed" label="I have read the code and will follow it" required />
      </Section>
    </FormOverlay>
  );
}

/** The code of conduct in force. The office sees who has accepted it; an auditor reads and accepts their own copy. */
export function ConductScreen({ conduct }: { conduct: Conduct }) {
  const toast = useToast();
  const [dialog, setDialog] = useState<"publish" | "accept" | null>(null);
  const { mine, acceptances } = conduct;
  const accepted = acceptances.filter((item) => item.acceptedAt).length;
  const saved = (message: string) => {
    setDialog(null);
    toast(message);
  };

  const document = (
    <Panel title={`Version ${conduct.version}`} description={`In force from ${formatDate(conduct.inForceFrom)}`}>
      <div className="stack">
        {conduct.sections.map((section, index) => (
          <div key={`${index}-${section.heading}`}>
            <h3>
              {index + 1}. {section.heading}
            </h3>
            {section.text.split("\n").map((line, at) => (
              <p key={at} className="soft" style={{ marginTop: 6 }}>
                {line}
              </p>
            ))}
          </div>
        ))}
        {conduct.version === FIRST_VERSION ? <p className="muted small">Draft wording. Replace it with your approved text.</p> : null}
      </div>
    </Panel>
  );

  if (mine) {
    return (
      <>
        <PageHead title="Code of conduct" description="Every auditor accepts this before taking audits." crumbs={[["My profile", "/my-profile"]]} />
        <div className="stack">
          {mine.acceptedAt ? (
            <Note kind="ok">
              You accepted version {conduct.version} on {formatDate(mine.acceptedAt)}.
            </Note>
          ) : (
            <Note kind="warn">Read and accept the code. New offers wait until you do.</Note>
          )}
          {document}
          {mine.acceptedAt ? null : (
            <div>
              <Button kind="p" icon="file-signature" onClick={() => setDialog("accept")}>
                Accept the code of conduct
              </Button>
            </div>
          )}
        </div>
        {dialog === "accept" ? <AcceptForm conduct={conduct} name={mine.fullName} onClose={() => setDialog(null)} onSaved={saved} /> : null}
      </>
    );
  }

  return (
    <>
      <PageHead
        title="Code of conduct"
        description="Auditors without an acceptance get no offers."
        actions={
          conduct.canPublish ? (
            <Button kind="p" icon="pencil" onClick={() => setDialog("publish")}>
              Publish new version
            </Button>
          ) : null
        }
      />
      <div className="cols">
        <div className="c7">{document}</div>
        <div className="c5">
          <Panel
            title="Acceptance"
            description={`${accepted} of ${acceptances.length} accepted`}
            raw
            right={
              conduct.canRemind && accepted < acceptances.length ? (
                <Button
                  small
                  icon="bell"
                  onClick={async () => {
                    const result = await remindPending();
                    toast(result.ok ? result.message : result.error, !result.ok);
                  }}
                >
                  Remind pending
                </Button>
              ) : null
            }
          >
            {acceptances.length ? (
              <div className="li">
                {acceptances.map((item) => (
                  <Link key={item.auditorId} href={`/auditors/${item.auditorId}`}>
                    <Avatar name={item.fullName} size="sm" />
                    <span className="cell sp">
                      <b>{item.fullName}</b>
                      <small>{item.acceptedAt ? `Accepted ${formatDate(item.acceptedAt)}` : EMPLOYMENT_LABELS[item.employment]}</small>
                    </span>
                    <Pill>{item.acceptedAt ? "Accepted" : "Pending"}</Pill>
                  </Link>
                ))}
              </div>
            ) : (
              <div className="bd">
                <p className="muted">No auditors in the pool yet.</p>
              </div>
            )}
          </Panel>
        </div>
      </div>
      {dialog === "publish" ? <PublishForm conduct={conduct} onClose={() => setDialog(null)} onSaved={saved} /> : null}
    </>
  );
}
