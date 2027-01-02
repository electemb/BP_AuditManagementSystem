"use client";

import { useState } from "react";
import { Cell, Due } from "@/components/data";
import { Check, FormOverlay, RadioCards, Section, SelectInput, TextArea, TextInput, useFormModel } from "@/components/fields";
import { Grid, type GridColumn } from "@/components/grid";
import { Overlay, useToast } from "@/components/overlay";
import { Button, DescriptionList, Note, PageHead, Pill } from "@/components/ui";
import type { DataRequest, DataRequestList } from "@/lib/admin-types";
import { saveCsv } from "@/lib/download";
import { formatDate } from "@/lib/format";
import { completeRequest, exportPersonalData, recordRequest, type CompleteValues, type RequestValues } from "./actions";

const status = (row: DataRequest) => (row.status === "Completed" ? "Completed" : "In progress");

const TYPES = [
  { value: "Access", label: "Access", sub: "Send a copy of their data" },
  { value: "Correction", label: "Correction", sub: "Fix wrong details" },
  { value: "Deletion", label: "Deletion", sub: "Erase what we may erase" },
];

const COMPLETE: Record<DataRequest["type"], string> = {
  Access: "Confirm the export was sent to the person.",
  Correction: "Confirm the details are corrected.",
  Deletion: "Confirm the data is erased. Invoices and audit records are kept as the law requires.",
};

const COLUMNS: GridColumn<DataRequest>[] = [
  { key: "number", label: "Request", value: (row) => `${row.number} ${row.type}`, render: (row) => <div className="nw"><Cell title={row.number} sub={row.type} /></div> },
  { key: "type", label: "Type", hidden: true, value: (row) => row.type },
  { key: "person", label: "Person", value: (row) => `${row.personName} ${row.companyName}`, render: (row) => <Cell title={row.personName} sub={row.companyName} /> },
  { key: "received", label: "Received", value: (row) => row.receivedOn, render: (row) => <span className="num nw">{formatDate(row.receivedOn)}</span> },
  { key: "due", label: "Due", value: (row) => row.dueOn, render: (row) => <Due date={row.dueOn} done={row.status === "Completed"} /> },
  { key: "details", label: "Details", value: (row) => row.outcome ?? row.details },
  { key: "identity", label: "Identity", value: (row) => (row.identityChecked ? "Checked" : "Not checked") },
  { key: "status", label: "Status", value: status, render: (row) => <Pill>{status(row)}</Pill> },
];

function checkRequest(values: RequestValues): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.type) errors.type = "Choose what the person asked for.";
  if (!values.personName.trim()) errors.personName = "Enter the person's name.";
  if (!values.companyId) errors.companyId = "Choose the company.";
  if (!values.receivedOn) errors.receivedOn = "Enter the date the request came in.";
  if (!values.details.trim()) errors.details = "Describe the request.";
  return errors;
}

type FormProps = { onClose: () => void; onSaved: (message: string) => void };

function RecordForm({ list, onClose, onSaved }: FormProps & { list: DataRequestList }) {
  const form = useFormModel<RequestValues>({ type: "", personName: "", companyId: "", receivedOn: list.today, identityChecked: false, details: "" }, checkRequest);
  return (
    <FormOverlay
      form={form}
      title="Record a data request"
      description="The 30-day limit starts on the date received."
      submitLabel="Record request"
      onClose={onClose}
      onSubmit={() => form.submit(recordRequest, onSaved)}
    >
      <Section>
        <RadioCards form={form} name="type" label="Request" required options={TYPES} />
        <TextInput form={form} name="personName" label="Person" required hint="As the name is written on their records" />
        <SelectInput form={form} name="companyId" label="Company" required options={list.companies.map((company) => ({ value: company.id, label: company.name }))} />
        <TextInput form={form} name="receivedOn" type="date" label="Received on" required max={list.today} />
        <Check form={form} name="identityChecked" label="Identity checked" hint="Needed before any data is sent" />
        <TextArea form={form} name="details" label="Details" required span={12} />
      </Section>
    </FormOverlay>
  );
}

function CompleteForm({ request, onClose, onSaved }: FormProps & { request: DataRequest }) {
  const form = useFormModel<CompleteValues>({ outcome: "", identityChecked: request.identityChecked }, (values) => ({
    ...(values.outcome.trim() ? {} : { outcome: "Say what was done." }),
    ...(values.identityChecked ? {} : { identityChecked: "Check who is asking before you complete the request." }),
  }));
  return (
    <FormOverlay
      form={form}
      size="sm"
      title={`Complete ${request.number}?`}
      description={COMPLETE[request.type]}
      submitLabel="Mark as completed"
      onClose={onClose}
      onSubmit={() => form.submit((values) => completeRequest(request.id, values), onSaved)}
    >
      <Section>
        {request.identityChecked ? null : <Check form={form} name="identityChecked" label="I checked who is asking" required />}
        <TextArea form={form} name="outcome" label="What was done" required span={12} />
      </Section>
    </FormOverlay>
  );
}

/** What people ask about their own data, each with a 30-day limit (SRS NFR-PII-02 to 04). */
export function RequestsScreen({ list }: { list: DataRequestList }) {
  const toast = useToast();
  const [dialog, setDialog] = useState<"new" | { view: DataRequest } | { complete: DataRequest } | null>(null);
  const close = () => setDialog(null);
  const saved = (message: string) => {
    toast(message);
    close();
  };

  async function exportData(row: DataRequest) {
    const result = await exportPersonalData(row.id);
    if (!result.ok) return toast(result.error, true);
    if (!result.data.items.length) return toast(`Nothing is held about ${row.personName} at ${row.companyName}. Check how the name is written.`, true);
    saveCsv(`Personal data ${row.number}`, [["Record", "Field", "Value"], ...result.data.items.map((item) => [item.record, item.field, item.value])]);
    toast(result.message);
  }

  const view = dialog && typeof dialog === "object" && "view" in dialog ? dialog.view : null;
  return (
    <>
      <PageHead
        title="Data requests"
        description="Requests from people about their personal data, each with a 30-day limit."
        actions={
          <Button kind="p" icon="plus" onClick={() => setDialog("new")}>
            Record request
          </Button>
        }
      />
      <Grid
        name="Data requests"
        rows={list.items}
        rowId={(row) => row.id}
        columns={COLUMNS}
        placeholder="Search person or company"
        sort={["due", -1]}
        segments={[
          { label: "All" },
          { label: "Open", test: (row) => row.status !== "Completed" },
          { label: "Completed", test: (row) => row.status === "Completed" },
        ]}
        filters={[{ key: "type", label: "Type" }]}
        onOpen={(row) => setDialog({ view: row })}
        actions={(row) => [
          { label: "View request", icon: "eye", onSelect: () => setDialog({ view: row }) },
          row.status !== "Completed" && { label: "Mark as completed", icon: "check", onSelect: () => setDialog({ complete: row }) },
          row.type === "Access" && row.identityChecked && { label: "Export this person\u2019s data", icon: "download", onSelect: () => void exportData(row) },
        ]}
        empty={["inbox", "No data requests", "Record one here when a person asks about their data. Requests through a client link also appear here."]}
      />
      {dialog === "new" ? <RecordForm list={list} onClose={close} onSaved={saved} /> : null}
      {dialog && typeof dialog === "object" && "complete" in dialog ? <CompleteForm request={dialog.complete} onClose={close} onSaved={saved} /> : null}
      {view ? (
        <Overlay title={view.number} description={`${view.type} request`} onClose={close} footer={<Button onClick={close}>Close</Button>}>
          <div className="bd stack">
            {view.fromClientLink && !view.identityChecked ? <Note kind="warn">This came through a client link. Check who is asking before you act on it.</Note> : null}
            <DescriptionList
              items={[
                ["Person", view.personName],
                ["Company", view.companyName],
                ["Received", formatDate(view.receivedOn)],
                ["Due", formatDate(view.dueOn)],
                ["Identity", view.identityChecked ? "Checked" : "Not checked"],
                ["Status", <Pill key="status">{status(view)}</Pill>],
                ["Details", view.details],
                ...(view.completedOn
                  ? ([
                      ["Completed on", formatDate(view.completedOn)],
                      ["Completed by", view.completedByName],
                      ["What was done", view.outcome],
                    ] as [string, string | null][])
                  : []),
              ]}
            />
          </div>
        </Overlay>
      ) : null}
    </>
  );
}
