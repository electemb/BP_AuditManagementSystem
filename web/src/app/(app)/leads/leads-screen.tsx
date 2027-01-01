"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Cell, Due, Muted, Segments } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { useToast } from "@/components/overlay";
import { Button, PageHead, Pill, Who, type Tone } from "@/components/ui";
import type { ClientOptions, ClientRights, Lead, LeadStage } from "@/lib/client-types";
import { daysUntil, formatDate, lakh, money, relativeDay } from "@/lib/format";
import { moveLead } from "./actions";
import { LeadDialogs, STAGES, isOpen, schemeName, type LeadDialog } from "./lead-forms";

export const STAGE_TONES: Record<LeadStage, Tone> = { New: "info", Contacted: "teal", Qualified: "vio", Converted: "ok", Lost: "bad" };

const SEGMENTS = [
  { label: "All" },
  { label: "Open", test: isOpen },
  { label: "Follow-up due", test: (lead: Lead) => Boolean(lead.nextFollowUpOn) && daysUntil(lead.nextFollowUpOn!) <= 0 },
  { label: "Converted", test: (lead: Lead) => lead.stage === "Converted" },
  { label: "Lost", test: (lead: Lead) => lead.stage === "Lost" },
];

export function LeadsScreen({ leads, options, rights }: { leads: Lead[]; options: ClientOptions; rights: ClientRights }) {
  const [view, setView] = useState<"list" | "board">("list");
  const [dialog, setDialog] = useState<LeadDialog | null>(null);
  const router = useRouter();

  const columns: GridColumn<Lead>[] = [
    { key: "name", label: "Lead", value: (l) => `${l.businessName} ${l.contactName ?? ""}`, render: (l) => <Cell title={l.businessName} sub={l.contactName} /> },
    { key: "scheme", label: "Scheme", value: (l) => schemeName(options, l.schemeCode) },
    { key: "city", label: "City", value: (l) => l.city ?? "" },
    { key: "source", label: "Source", value: (l) => l.source ?? "" },
    { key: "stage", label: "Stage", value: (l) => l.stage, render: (l) => <Pill tone={STAGE_TONES[l.stage]}>{l.stage}</Pill> },
    { key: "value", label: "Estimated value", right: true, value: (l) => l.estimatedValue ?? "", render: (l) => (l.estimatedValue === null ? <Muted>Not set</Muted> : money(l.estimatedValue)) },
    { key: "next", label: "Next follow-up", value: (l) => l.nextFollowUpOn ?? "", render: (l) => <Due date={l.nextFollowUpOn} none="None" /> },
    { key: "owner", label: "Owner", value: (l) => l.ownerName ?? "", render: (l) => (l.ownerName ? <Who name={l.ownerName} /> : <Muted>Not assigned</Muted>) },
    { key: "added", label: "Added", hidden: true, value: (l) => l.createdAt, render: (l) => <span className="num nw">{formatDate(l.createdAt)}</span> },
  ];

  const actions = (lead: Lead) => [
    { label: "View lead", icon: "eye", onSelect: () => router.push(`/leads/${lead.id}`) },
    rights.update && { label: "Edit lead", icon: "pencil", onSelect: () => setDialog({ kind: "edit", lead }) },
    rights.update && lead.stage !== "Converted" && { label: "Log activity", icon: "phone", onSelect: () => setDialog({ kind: "activity", lead }) },
    rights.enroll && lead.stage !== "Converted" && {
      label: "Convert to enrollment",
      icon: "file-pen-line",
      onSelect: () => router.push(`/enrollments/new?lead=${lead.id}`),
    },
    rights.update && { label: "Delete lead", icon: "trash-2", danger: true, onSelect: () => setDialog({ kind: "delete", lead }) },
  ];

  return (
    <>
      <PageHead
        title="Leads"
        description="Enquiries from first contact to enrollment."
        actions={
          <>
            <Segments
              value={view}
              onChange={setView}
              options={[
                ["list", "List"],
                ["board", "Board"],
              ]}
            />
            {rights.create ? (
              <Button kind="p" icon="plus" onClick={() => setDialog({ kind: "add" })}>
                Add lead
              </Button>
            ) : null}
          </>
        }
      />
      {view === "board" ? (
        <Board leads={leads} options={options} canMove={rights.update} />
      ) : (
        <Grid
          name="Leads"
          rows={leads}
          rowId={(lead) => lead.id}
          columns={columns}
          placeholder="Search name, contact or city"
          sort={["next", 1]}
          segments={SEGMENTS}
          filters={[
            { key: "stage", label: "Stage" },
            { key: "source", label: "Source" },
            { key: "scheme", label: "Scheme" },
            { key: "owner", label: "Owner" },
          ]}
          actions={actions}
          onOpen={(lead) => router.push(`/leads/${lead.id}`)}
          bulk={rights.update ? [{ label: "Assign owner", icon: "user", onRun: (ids, done) => setDialog({ kind: "assign", ids, done }) }] : undefined}
          empty={["target", "No leads yet", "Add an enquiry to start the pipeline."]}
        />
      )}
      <LeadDialogs dialog={dialog} options={options} userId={rights.userId} onClose={() => setDialog(null)} />
    </>
  );
}

/** The pipeline as columns. A card is dragged to another column to change its stage. */
function Board({ leads, options, canMove }: { leads: Lead[]; options: ClientOptions; canMove: boolean }) {
  const [over, setOver] = useState<LeadStage | null>(null);
  // Where a card was just dropped, shown until the saved list arrives.
  const [moved, setMoved] = useState<Record<string, LeadStage>>({});
  const toast = useToast();
  const placed = leads.map((lead) => (moved[lead.id] ? { ...lead, stage: moved[lead.id] } : lead));

  async function drop(stage: LeadStage, id: string) {
    setOver(null);
    const lead = leads.find((item) => item.id === id);
    if (!lead || lead.stage === stage) return;
    if (stage === "Converted") {
      toast("A lead becomes converted when an enrollment is created from it.", true);
      return;
    }
    setMoved((current) => ({ ...current, [id]: stage }));
    const result = await moveLead(id, lead.businessName, stage);
    toast(result.ok ? result.message : result.error, !result.ok);
    setMoved((current) => Object.fromEntries(Object.entries(current).filter(([key]) => key !== id)));
  }

  return (
    <div className="kb">
      {STAGES.map((stage) => {
        const list = placed.filter((lead) => lead.stage === stage);
        return (
          <section
            key={stage}
            className={`kc ${over === stage ? "over" : ""}`}
            aria-label={stage}
            onDragOver={(event) => {
              event.preventDefault();
              setOver(stage);
            }}
            onDragLeave={(event) => {
              if (!event.currentTarget.contains(event.relatedTarget as Node)) setOver(null);
            }}
            onDrop={(event) => {
              event.preventDefault();
              void drop(stage, event.dataTransfer.getData("text/plain"));
            }}
          >
            <header>
              {stage}
              <span className="cnt" style={{ background: "var(--panel)" }}>
                {list.length}
              </span>
              <span className="sp" />
              <span className="small muted num">{lakh(list.reduce((sum, lead) => sum + (lead.estimatedValue ?? 0), 0))}</span>
            </header>
            {list.map((lead) => (
              <Link
                key={lead.id}
                className="kd"
                style={{ color: "inherit", textDecoration: "none" }}
                href={`/leads/${lead.id}`}
                draggable={canMove && stage !== "Converted"}
                onDragStart={(event) => event.dataTransfer.setData("text/plain", lead.id)}
              >
                <b className="strong">{lead.businessName}</b>
                <p>{[lead.contactName, lead.city].filter(Boolean).join(", ")}</p>
                <div className="row">
                  <span className="tag">{schemeName(options, lead.schemeCode)}</span>
                  <span className="sp" />
                  {lead.nextFollowUpOn && isOpen(lead) ? (
                    <span className={`small ${daysUntil(lead.nextFollowUpOn) < 0 ? "bad-t" : "muted"}`}>{relativeDay(lead.nextFollowUpOn)}</span>
                  ) : null}
                </div>
              </Link>
            ))}
          </section>
        );
      })}
    </div>
  );
}
