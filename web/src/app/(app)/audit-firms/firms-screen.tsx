"use client";

import Link from "next/link";
import { useState } from "react";
import { Cell, Due } from "@/components/data";
import { FileInput, FormOverlay, Section, SelectInput, TextInput, useFormModel } from "@/components/fields";
import { Grid, type GridColumn } from "@/components/grid";
import { Overlay, useToast } from "@/components/overlay";
import { Avatar, Button, DescriptionList, Empty, PageHead, Pill } from "@/components/ui";
import type { AuditFirm, AuditFirmList } from "@/lib/auditor-types";
import { downloadFile } from "@/lib/download";
import { formatDate, plural } from "@/lib/format";
import { saveFirm } from "../auditors/actions";
import { FILE_HELP, checkFirm, firmFormData, type FirmValues } from "../auditors/auditor-model";

const COLUMNS: GridColumn<AuditFirm>[] = [
  { key: "name", label: "Firm", value: (row) => `${row.name} ${row.city}`, render: (row) => <Cell title={row.name} sub={row.city} /> },
  { key: "contact", label: "Contact", value: (row) => `${row.contactName} ${row.phone}`, render: (row) => <Cell title={row.contactName} sub={row.phone} /> },
  { key: "auditors", label: "Auditors", value: (row) => row.auditors.length, render: (row) => <span className="num">{row.auditors.length}</span> },
  { key: "contractTo", label: "Contract ends", value: (row) => row.contractTo, render: (row) => (row.status === "Ended" ? <span className="num nw">{formatDate(row.contractTo)}</span> : <Due date={row.contractTo} />) },
  { key: "status", label: "Status", value: (row) => row.status, render: (row) => <Pill>{row.status}</Pill> },
];

type Dialog = { kind: "view"; firm: AuditFirm } | { kind: "form"; firm?: AuditFirm };

/** Firms that supply external auditors (SRS FR-ADR-04). */
export function FirmsScreen({ list }: { list: AuditFirmList }) {
  const toast = useToast();
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const close = () => setDialog(null);
  // The drawer shows the list's current copy, so it is right after a save.
  const viewed = dialog?.kind === "view" ? (list.items.find((firm) => firm.id === dialog.firm.id) ?? dialog.firm) : null;

  return (
    <>
      <PageHead
        title="Audit firms"
        description="Firms that supply external auditors."
        actions={
          list.canCreate ? (
            <Button kind="p" icon="plus" onClick={() => setDialog({ kind: "form" })}>
              Add audit firm
            </Button>
          ) : null
        }
      />
      <Grid
        name="Audit firms"
        rows={list.items}
        rowId={(row) => row.id}
        columns={COLUMNS}
        placeholder="Search firm or city"
        sort={["name", 1]}
        filters={[{ key: "status", label: "Status" }]}
        onOpen={(firm) => setDialog({ kind: "view", firm })}
        actions={(firm) => [
          { label: "View firm", icon: "eye", onSelect: () => setDialog({ kind: "view", firm }) },
          list.canUpdate && { label: "Edit", icon: "pencil", onSelect: () => setDialog({ kind: "form", firm }) },
        ]}
        empty={["building-2", "No audit firms yet", "Add the firms whose auditors you engage."]}
      />
      {viewed ? (
        <FirmDrawer firm={viewed} onClose={close} onEdit={list.canUpdate ? () => setDialog({ kind: "form", firm: viewed }) : undefined} />
      ) : null}
      {dialog?.kind === "form" ? (
        <FirmForm
          firm={dialog.firm}
          today={list.today}
          onClose={close}
          onSaved={(message) => {
            close();
            toast(message);
          }}
        />
      ) : null}
    </>
  );
}

function FirmDrawer({ firm, onClose, onEdit }: { firm: AuditFirm; onClose: () => void; onEdit?: () => void }) {
  const toast = useToast();
  const openContract = async () => {
    const message = await downloadFile(`/audit-firms/${firm.id}/contract`, {}, firm.contractFileName ?? "signed-contract");
    if (message) toast(message, true);
  };

  return (
    <Overlay
      drawer
      title={firm.name}
      description={firm.city}
      onClose={onClose}
      footer={
        <>
          <Button onClick={onClose}>Close</Button>
          {onEdit ? (
            <Button kind="p" icon="pencil" onClick={onEdit}>
              Edit
            </Button>
          ) : null}
        </>
      }
    >
      <div className="bd">
        <div className="stack">
          <DescriptionList
            items={[
              ["Status", <Pill key="status">{firm.status}</Pill>],
              ["City", firm.city],
              ["GSTIN or tax ID", <span key="tax" className="num">{firm.taxId}</span>],
              ["Contact", firm.contactName],
              ["Phone", <span key="phone" className="num">{firm.phone}</span>],
              ["Email", firm.email],
              ["Contract", `${formatDate(firm.contractFrom)} to ${formatDate(firm.contractTo)}`],
              [
                "Signed contract",
                firm.contractFileName ? (
                  <button key="file" type="button" className="lk" onClick={openContract}>
                    {firm.contractFileName}
                  </button>
                ) : (
                  "Not on file"
                ),
              ],
            ]}
          />
          <section className="pn">
            <header>
              <h2>Auditors from this firm</h2>
              <span className="cnt">{firm.auditors.length}</span>
            </header>
            {firm.auditors.length ? (
              <div className="li">
                {firm.auditors.map((auditor) => (
                  <Link key={auditor.id} href={`/auditors/${auditor.id}`}>
                    <Avatar name={auditor.fullName} />
                    <span className="cell">
                      <b>{auditor.fullName}</b>
                      <small>{auditor.baseCity}</small>
                    </span>
                    <Pill>{auditor.status}</Pill>
                  </Link>
                ))}
              </div>
            ) : (
              <Empty icon="users" title="No auditors yet" description="Choose this firm when adding an auditor." />
            )}
          </section>
        </div>
      </div>
    </Overlay>
  );
}

function FirmForm({ firm, today, onClose, onSaved }: { firm?: AuditFirm; today: string; onClose: () => void; onSaved: (message: string) => void }) {
  const form = useFormModel<FirmValues>(
    {
      name: firm?.name ?? "",
      city: firm?.city ?? "",
      taxId: firm?.taxId ?? "",
      contactName: firm?.contactName ?? "",
      phone: firm?.phone ?? "",
      email: firm?.email ?? "",
      status: firm?.status ?? "Active",
      contractFrom: firm?.contractFrom ?? today,
      contractTo: firm?.contractTo ?? "",
      file: null,
    },
    checkFirm,
  );
  const active = firm?.auditors.filter((auditor) => auditor.status !== "Ended").length ?? 0;

  return (
    <FormOverlay
      form={form}
      drawer
      title={firm ? "Edit audit firm" : "Add audit firm"}
      description={firm?.name}
      submitLabel={firm ? "Save changes" : "Add audit firm"}
      onClose={onClose}
      onSubmit={() => form.submit((values) => saveFirm(firm?.id ?? null, firmFormData(values)), onSaved)}
    >
      <Section title="Firm">
        <TextInput form={form} name="name" label="Firm name" required />
        <TextInput form={form} name="city" label="City" required />
        <TextInput form={form} name="taxId" label="GSTIN or tax ID" required upper />
        <SelectInput
          form={form}
          name="status"
          label="Status"
          required
          placeholder={null}
          options={["Active", "Ended"]}
          hint={form.values.status === "Ended" && active ? `${plural(active, "auditor")} from this firm ${active === 1 ? "stays" : "stay"} in the pool` : undefined}
        />
      </Section>
      <Section title="Contact">
        <TextInput form={form} name="contactName" label="Contact name" required />
        <TextInput form={form} name="phone" type="tel" label="Phone" required placeholder="+91 98765 43210" />
        <TextInput form={form} name="email" type="email" label="Email" required span={12} />
      </Section>
      <Section title="Contract">
        <TextInput form={form} name="contractFrom" type="date" label="Contract from" required />
        <TextInput form={form} name="contractTo" type="date" label="Contract to" required min={form.values.contractFrom || undefined} />
        <FileInput form={form} name="file" label="Signed contract" optional help={FILE_HELP} current={firm?.contractFileName ?? undefined} />
      </Section>
    </FormOverlay>
  );
}
