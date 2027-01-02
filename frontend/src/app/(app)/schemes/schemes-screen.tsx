"use client";

import { useState } from "react";
import { Check, FormOverlay, Lines, Section, SelectInput, TextInput, useFormModel, type LineColumn } from "@/components/fields";
import { useToast } from "@/components/overlay";
import { Button, DescriptionList, PageHead, Panel, Pill } from "@/components/ui";
import type { Scheme, SchemeList } from "@/lib/scheduling-types";
import { saveScheme } from "./actions";
import { checkScheme, schemeValues, type SchemeValues } from "./scheme-model";

const nameColumn = (label: string): LineColumn<{ name: string }> => ({
  key: "name",
  label,
  required: true,
  cell: (row, set, text, invalid) => (
    <input className="in" aria-label={text} aria-invalid={invalid || undefined} autoComplete="off" maxLength={label === "Severity" ? 40 : 100} value={row.name} onChange={(event) => set({ name: event.target.value })} />
  ),
});

const SEVERITY_COLUMNS: LineColumn<{ name: string; days: string }>[] = [
  nameColumn("Severity") as unknown as LineColumn<{ name: string; days: string }>,
  {
    key: "days",
    label: "Days to fix",
    required: true,
    width: "35%",
    cell: (row, set, label, invalid) => (
      <input className="in" inputMode="numeric" aria-label={label} aria-invalid={invalid || undefined} autoComplete="off" value={row.days} onChange={(event) => set({ days: event.target.value })} />
    ),
  },
];

const STAGE_COLUMNS = [nameColumn("Stage")];

function SchemeForm({ scheme, onClose, onSaved }: { scheme: Scheme | null; onClose: () => void; onSaved: (message: string) => void }) {
  const form = useFormModel<SchemeValues>(schemeValues(scheme), checkScheme);
  return (
    <FormOverlay
      form={form}
      drawer
      title={scheme ? "Edit scheme" : "Add scheme"}
      description={scheme ? "Audits already on the portal keep the stages they started with." : "Adding a scheme needs no code change."}
      submitLabel={scheme ? "Save changes" : "Add scheme"}
      onClose={onClose}
      onSubmit={() => form.submit((values) => saveScheme(scheme?.id ?? null, values), onSaved)}
    >
      <Section title="Scheme">
        <TextInput form={form} name="name" label="Scheme name" required />
        <TextInput form={form} name="portalName" label="Portal name" required />
        <TextInput form={form} name="portalUrl" label="Portal address" required />
        <TextInput form={form} name="facilityIdLabel" label="Name of the facility ID" required hint="For example: Site reference" />
        <TextInput form={form} name="qualification" label="Auditor qualification needed" required span={12} />
        <SelectInput form={form} name="status" label="Status" required placeholder={null} options={["Live", "Draft"]} hint="Only a live scheme is offered on new work." />
        <TextInput form={form} name="lateAfterDays" label="Late after no update for, in days" required />
        <Check form={form} name="reviewRequired" label="Internal review before portal submission" switchLook span={12} />
        <Check form={form} name="storesReport" label="The scheme allows us to store a copy of the report" switchLook span={12} />
      </Section>
      <Section title="Finding severities" description="Default days a factory has to fix each one. The most serious first.">
        <Lines form={form} name="severities" columns={SEVERITY_COLUMNS} addLabel="Add severity" blank={() => ({ name: "", days: "" })} />
      </Section>
      <Section title="Portal stages" description="In the order the audit passes through them. The last one is the published report.">
        <Lines form={form} name="stages" columns={STAGE_COLUMNS} addLabel="Add stage" blank={() => ({ name: "" })} />
      </Section>
    </FormOverlay>
  );
}

function SchemePanel({ scheme, onEdit }: { scheme: Scheme; onEdit: (() => void) | null }) {
  const longest = Math.max(1, ...scheme.severities.map((severity) => severity.days));
  return (
    <Panel
      title={scheme.name}
      right={
        <>
          <Pill>{scheme.status}</Pill>
          {onEdit ? (
            <Button small icon="pencil" onClick={onEdit}>
              Edit
            </Button>
          ) : null}
        </>
      }
    >
      <div className="cols">
        <div className="c5">
          <DescriptionList
            items={[
              [
                "Portal",
                <a key="p" href={scheme.portalUrl} target="_blank" rel="noopener noreferrer">
                  {scheme.portalName}
                </a>,
              ],
              ["Qualification", scheme.qualification],
              ["Internal review", scheme.reviewRequired ? "Required" : "Not required"],
              ["Store the report", scheme.storesReport ? "Allowed" : "Not allowed"],
              ["Late after", `${scheme.lateAfterDays} days without an update`],
              ["Audits so far", scheme.audits],
            ]}
          />
        </div>
        <div className="c4">
          <h3 style={{ marginBottom: 10 }}>Days to fix a finding</h3>
          <div className="hb">
            {scheme.severities.map((severity) => (
              <div key={severity.name}>
                <span className="trunc">{severity.name}</span>
                <div className="bar">
                  <i style={{ width: `${(severity.days / longest) * 100}%`, background: "var(--c2)" }} />
                </div>
                <b className="num strong">{severity.days}</b>
              </div>
            ))}
          </div>
        </div>
        <div className="c3">
          <h3 style={{ marginBottom: 10 }}>Portal stages</h3>
          {scheme.stages.map((stage, index) => (
            <div key={stage} className="row" style={{ minHeight: 28 }}>
              <span className="num muted" style={{ width: 16 }}>
                {index + 1}
              </span>
              {stage}
            </div>
          ))}
        </div>
      </div>
    </Panel>
  );
}

/** The rules for each audit standard (SRS FR-PRT-01). */
export function SchemesScreen({ list }: { list: SchemeList }) {
  const toast = useToast();
  const [editing, setEditing] = useState<{ scheme: Scheme | null } | null>(null);
  return (
    <>
      <PageHead
        title="Schemes and portals"
        description="Rules for each audit standard: who is qualified, whether we review, and how long findings can stay open."
        actions={
          list.canManage ? (
            <Button kind="p" icon="plus" onClick={() => setEditing({ scheme: null })}>
              Add scheme
            </Button>
          ) : null
        }
      />
      <div className="stack">
        {list.items.map((scheme) => (
          <SchemePanel key={scheme.id} scheme={scheme} onEdit={list.canManage ? () => setEditing({ scheme }) : null} />
        ))}
      </div>
      {editing ? (
        <SchemeForm
          scheme={editing.scheme}
          onClose={() => setEditing(null)}
          onSaved={(message) => {
            setEditing(null);
            toast(message);
          }}
        />
      ) : null}
    </>
  );
}
