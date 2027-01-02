"use client";

import { useState } from "react";
import { Check, FormOverlay, MultiSelect, Section, TextArea, TextInput, useFormModel } from "@/components/fields";
import { Grid, type GridColumn } from "@/components/grid";
import { useToast } from "@/components/overlay";
import { Icon, Note, PageHead, Pill } from "@/components/ui";
import type { MessageTemplate, MessageTemplateList } from "@/lib/admin-types";
import { saveTemplate, switchTemplate, type TemplateValues } from "./actions";

const RULES: Record<MessageTemplate["dateRule"], string> = { Internal: "Internal", NoDate: "No date", AnnouncedOnly: "Announced only", WindowOnly: "Window only" };
const state = (row: MessageTemplate) => (row.enabled ? "On" : "Off");

const COLUMNS: GridColumn<MessageTemplate>[] = [
  { key: "event", label: "Event", value: (row) => row.eventName, render: (row) => <b className="strong">{row.eventName}</b> },
  { key: "to", label: "Sent to", value: (row) => row.sentTo },
  { key: "channels", label: "Channels", value: (row) => row.channels.join(", ") },
  {
    key: "rule",
    label: "Date check",
    value: (row) => RULES[row.dateRule],
    render: (row) =>
      row.dateRule === "Internal" ? (
        <span className="muted">Internal</span>
      ) : (
        <span className="secret" style={{ fontWeight: 400 }}>
          <Icon name="lock" />
          {RULES[row.dateRule]}
        </span>
      ),
  },
  { key: "status", label: "Status", value: state, render: (row) => <Pill tone={row.enabled ? "ok" : ""}>{state(row)}</Pill> },
];

/** The same rule as the API: every field in the text must be one this message may use. */
function checkFields(text: string, allowed: string[]): string | null {
  const wrong = [...text.matchAll(/\{\{\s*([^{}]*?)\s*\}\}/g)].map((match) => match[1]).find((name) => !allowed.includes(name));
  if (wrong === undefined) return null;
  return wrong === "audit_date" ? "Remove {{audit_date}}. This message can reach clients whose date is secret." : `Remove {{${wrong}}}. This message cannot use it.`;
}

function TemplateForm({ template, channels, onClose, onSaved }: { template: MessageTemplate; channels: string[]; onClose: () => void; onSaved: (message: string) => void }) {
  const form = useFormModel<TemplateValues>({ channels: template.channels, subject: template.subject, body: template.body, enabled: template.enabled }, (values) => {
    const errors: Record<string, string> = {};
    if (!values.channels.length) errors.channels = "Choose at least one channel.";
    const subject = values.subject.trim() ? checkFields(values.subject, template.fields) : "Enter the subject.";
    const body = values.body.trim() ? checkFields(values.body, template.fields) : "Enter the message.";
    if (subject) errors.subject = subject;
    if (body) errors.body = body;
    return errors;
  });
  return (
    <FormOverlay
      form={form}
      drawer
      title={template.eventName}
      description={`Sent to ${template.sentTo.toLowerCase()}`}
      submitLabel="Save template"
      onClose={onClose}
      onSubmit={() => form.submit((values) => saveTemplate(template.id, values), onSaved)}
    >
      <Section>
        <Check form={form} name="enabled" label="Send this message" switchLook />
        <MultiSelect form={form} name="channels" label="Channels" required span={12} options={channels} />
        <TextInput form={form} name="subject" label="Subject" required span={12} />
        <TextArea form={form} name="body" label="Message" required span={12} rows={9} />
        <div className="f s12">
          <Note>Fields you can use: {template.fields.map((field) => `{{${field}}}`).join(", ")}</Note>
        </div>
      </Section>
    </FormOverlay>
  );
}

/** What people are told, and how (SRS section 3.13). */
export function TemplatesScreen({ list }: { list: MessageTemplateList }) {
  const toast = useToast();
  const [editing, setEditing] = useState<MessageTemplate | null>(null);
  return (
    <>
      <PageHead title="Message templates" description="What people are told, and how. Messages to clients pass a check that blocks secret dates." />
      <div className="stack">
        <Note>Email and WhatsApp are not connected yet, so these messages are not sent. The wording is ready for when they are.</Note>
        <Grid
          name="Message templates"
          pageSize={25}
          rows={list.items}
          rowId={(row) => row.id}
          columns={COLUMNS}
          placeholder="Search event"
          filters={[{ key: "to", label: "Sent to" }]}
          onOpen={list.canManage ? setEditing : undefined}
          actions={
            list.canManage
              ? (row) => [
                  { label: "Edit template", icon: "pencil", onSelect: () => setEditing(row) },
                  {
                    label: row.enabled ? "Turn off" : "Turn on",
                    icon: row.enabled ? "bell-off" : "bell",
                    onSelect: async () => {
                      const result = await switchTemplate(row.id, !row.enabled);
                      toast(result.ok ? result.message : result.error, !result.ok);
                    },
                  },
                ]
              : undefined
          }
        />
      </div>
      {editing ? (
        <TemplateForm
          template={editing}
          channels={list.channels}
          onClose={() => setEditing(null)}
          onSaved={(message) => {
            toast(message);
            setEditing(null);
          }}
        />
      ) : null}
    </>
  );
}
