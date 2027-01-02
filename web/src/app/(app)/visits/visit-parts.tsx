"use client";

import { useState } from "react";
import { FileInput, FormOverlay, RadioCards, Section, SelectInput, TextArea, TextInput, useFormModel } from "@/components/fields";
import { ConfirmBox, Overlay, useToast } from "@/components/overlay";
import { Button, Icon, Note, Pill } from "@/components/ui";
import { downloadFile } from "@/lib/download";
import { formatDate, money } from "@/lib/format";
import type { ExpenseAuditOption, ExpenseLine, VisitState } from "@/lib/scheduling-types";
import { approveExpense, checkIn, checkOut, confirmFieldwork, confirmVisit, rejectExpense, submitExpense, type ManualVisitValues, type Position } from "./actions";
import { ARRIVAL_TIMES, EXPENSE_ICONS, expenseText, metres, metresBetween, visitPill } from "./visit-model";

type Saved = (message: string) => void;

export function VisitPill({ state, radius }: { state: VisitState; radius: number }) {
  const [label, tone] = visitPill(state, radius);
  return <Pill tone={tone}>{label}</Pill>;
}

/** A small picture of how far the check-in was from the facility pin, against the allowed distance. */
export function VisitMap({ distance, radius }: { distance: number; radius: number }) {
  const scale = 62 / radius;
  const far = distance > radius;
  const x = 110 + Math.min(96, distance * scale) * 0.86;
  const y = 78 - Math.min(66, distance * scale * 0.5);
  const colour = far ? "var(--bad)" : "var(--c1)";
  return (
    <svg viewBox="0 -12 220 172" role="img" aria-label={`Check-in ${distance} metres from the facility pin`} style={{ width: "100%", maxWidth: 300 }}>
      <circle cx="110" cy="78" r="62" fill="var(--tint)" stroke="var(--c1)" strokeDasharray="5 5" strokeWidth="1.5" />
      <path d={`M110 78L${x} ${y}`} stroke={colour} strokeWidth="1.5" />
      <circle cx="110" cy="78" r="6" fill="var(--c2)" stroke="var(--panel)" strokeWidth="2" />
      <circle cx={x} cy={y} r="6" fill={colour} stroke="var(--panel)" strokeWidth="2" />
      <text x="110" y="96" textAnchor="middle" style={{ font: "11px var(--sans)", fill: "var(--ink-2)" }}>
        Facility pin
      </text>
      <text x="110" y="155" textAnchor="middle" style={{ font: "11px var(--sans)", fill: "var(--ink-3)" }}>
        {metres(radius)}
      </text>
      <text x={Math.min(178, x)} y={y - 11} textAnchor="middle" style={{ font: "600 11px var(--sans)", fill: "var(--ink)" }}>
        {metres(distance)}
      </text>
    </svg>
  );
}

/** Hands the receipt of a claim to the browser. */
export function useReceipt() {
  const toast = useToast();
  return async (expense: ExpenseLine) => {
    const failure = await downloadFile(`/visits/expenses/${expense.id}/receipt`, {}, expense.receiptFileName);
    if (failure) toast(failure, true);
  };
}

/** One claim in a list: what it was for, how much, and where it stands. */
export function ExpenseRow({ expense, sub, onApprove }: { expense: ExpenseLine; sub?: string; onApprove?: () => void }) {
  const openReceipt = useReceipt();
  return (
    <div>
      <span className="av">
        <Icon name={EXPENSE_ICONS[expense.type] ?? "receipt"} />
      </span>
      <span className="cell">
        <b>{expense.type}</b>
        <small>
          {expenseText(expense)}
          {sub ? `. ${sub}` : ""}
          {expense.status === "Rejected" && expense.reason ? `. Rejected: ${expense.reason}` : ""}
        </small>
      </span>
      <button type="button" className="ib" aria-label={`Open the receipt for ${expense.number}`} title="View receipt" onClick={() => openReceipt(expense)}>
        <Icon name="receipt" />
      </button>
      <b className="num">{money(expense.amount)}</b>
      <Pill>{expense.status}</Pill>
      {onApprove && expense.status === "Submitted" ? (
        <Button small onClick={onApprove}>
          Approve
        </Button>
      ) : null}
    </div>
  );
}

type Site = { auditId: string; facilityName: string; latitude: number | null; longitude: number | null };

/**
 * Check-in or check-out from the auditor's phone. The phone's location is asked for, shown
 * against the facility pin, and sent with the answer. Being far away is flagged, never refused.
 */
export function CheckDialog({ site, out, radius, onClose, onSaved }: { site: Site; out?: boolean; radius: number; onClose: () => void; onSaved: Saved }) {
  const [position, setPosition] = useState<Position | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [locating, setLocating] = useState(false);
  const [busy, setBusy] = useState(false);
  const pinned = site.latitude !== null && site.longitude !== null;
  const distance = position && pinned ? metresBetween({ latitude: site.latitude!, longitude: site.longitude! }, position) : null;

  function locate() {
    if (!navigator.geolocation) {
      setProblem("This browser cannot share a location.");
      return;
    }
    setLocating(true);
    navigator.geolocation.getCurrentPosition(
      (found) => {
        setLocating(false);
        setProblem(null);
        setPosition({ latitude: Number(found.coords.latitude.toFixed(6)), longitude: Number(found.coords.longitude.toFixed(6)) });
      },
      () => {
        setLocating(false);
        setProblem("Your location was not shared. Turn on location for this site and try again.");
      },
      { enableHighAccuracy: true, timeout: 15_000 },
    );
  }

  async function send() {
    if (!position) return;
    setBusy(true);
    const result = await (out ? checkOut : checkIn)(site.auditId, position);
    setBusy(false);
    if (result.ok) onSaved(result.message);
    else setProblem(result.error);
  }

  return (
    <Overlay
      title={out ? "Check out" : "Check in"}
      description={site.facilityName}
      size="sm"
      onClose={onClose}
      footer={
        <>
          <Button onClick={onClose}>Cancel</Button>
          <Button kind="p" disabled={!position || busy} aria-busy={busy} onClick={send}>
            {out ? "Check out" : "Check in"}
          </Button>
        </>
      }
    >
      <div className="bd stack">
        {position === null ? <p className="soft">Share your location so we can confirm you are at the facility.</p> : null}
        {distance !== null ? (
          <>
            <div style={{ textAlign: "center" }}>
              <VisitMap distance={distance} radius={radius} />
            </div>
            {distance > radius ? (
              <Note kind="bad">You are {metres(distance)} from the facility pin. You can still continue, and it will be flagged.</Note>
            ) : (
              <Note kind="ok">You are at the facility.</Note>
            )}
          </>
        ) : null}
        {position !== null && !pinned ? <Note>Your location is ready. This facility has no pin to measure from, so only the location is kept.</Note> : null}
        {problem ? <Note kind="warn">{problem}</Note> : null}
        <div className="row wrap">
          <Button icon="locate-fixed" disabled={locating} aria-busy={locating} onClick={locate}>
            Get my location
          </Button>
        </div>
        {out ? null : <p className="muted small">No signal? Call Operations, who can confirm the visit.</p>}
      </div>
    </Overlay>
  );
}

type ExpenseValues = { auditId: string; type: string; from: string; to: string; kilometres: string; spentOn: string; amount: string; description: string; file: File | null };

/** A claim for travel, food or lodging, with its receipt. */
export function ExpenseForm({
  audits,
  auditId,
  today,
  onClose,
  onSaved,
}: {
  audits: ExpenseAuditOption[];
  auditId?: string;
  today: string;
  onClose: () => void;
  onSaved: Saved;
}) {
  const form = useFormModel<ExpenseValues>(
    { auditId: auditId ?? (audits.length === 1 ? audits[0].auditId : ""), type: "", from: "", to: "", kilometres: "", spentOn: today, amount: "", description: "", file: null },
    (values) => {
      const errors: Record<string, string> = {};
      const travel = values.type === "Travel";
      if (!values.auditId) errors.auditId = "Choose the audit.";
      if (!values.type) errors.type = "Choose the type.";
      if (travel && !values.from.trim()) errors.from = "Enter where you travelled from.";
      if (travel && !values.to.trim()) errors.to = "Enter where you travelled to.";
      if (travel && values.kilometres.trim() && !(Number(values.kilometres) >= 0)) errors.kilometres = "Enter the distance in km.";
      if (!values.spentOn) errors.spentOn = "Choose the date.";
      else if (values.spentOn > today) errors.spentOn = "Choose today or an earlier date.";
      if (!(Number(values.amount) >= 1)) errors.amount = "Enter an amount of 1 or more.";
      if (!values.description.trim()) errors.description = "Enter a description.";
      if (!values.file) errors.file = "Attach the receipt or ticket.";
      return errors;
    },
  );
  const travel = form.values.type === "Travel";

  function data(values: ExpenseValues): FormData {
    const body = new FormData();
    body.set("auditId", values.auditId);
    body.set("type", values.type);
    if (values.type === "Travel") {
      body.set("from", values.from.trim());
      body.set("to", values.to.trim());
      if (values.kilometres.trim()) body.set("kilometres", values.kilometres.trim());
    }
    body.set("spentOn", values.spentOn);
    body.set("amount", values.amount.trim());
    body.set("description", values.description.trim());
    if (values.file) body.set("file", values.file);
    return body;
  }

  return (
    <FormOverlay form={form} title="Add expense" submitLabel="Submit expense" onClose={onClose} onSubmit={() => form.submit((values) => submitExpense(data(values)), onSaved)}>
      <Section>
        <SelectInput
          form={form}
          name="auditId"
          label="Audit"
          required
          span={12}
          options={audits.map((audit) => ({ value: audit.auditId, label: `${audit.facilityName} (${audit.number}, ${formatDate(audit.firstDay)})` }))}
        />
        <RadioCards form={form} name="type" label="Type" required options={["Travel", "Food", "Lodging"].map((type) => ({ value: type, label: type }))} />
        {travel ? (
          <>
            <TextInput form={form} name="from" label="From" required />
            <TextInput form={form} name="to" label="To" required />
            <TextInput form={form} name="kilometres" label="Distance (km)" numeric optional />
          </>
        ) : null}
        <TextInput form={form} name="spentOn" type="date" label="Date" required max={today} />
        <TextInput form={form} name="amount" label="Amount" required numeric prefix="₹" />
        <TextInput form={form} name="description" label="Description" required span={12} />
        <FileInput form={form} name="file" label="Receipt" required span={12} help="PDF, JPG or PNG, up to 10 MB" />
      </Section>
    </FormOverlay>
  );
}

/** Operations record the arrival of an auditor who could not check in from a phone. */
export function ManualVisitForm({ auditId, facilityName, today, onClose, onSaved }: { auditId: string; facilityName: string; today: string; onClose: () => void; onSaved: Saved }) {
  const form = useFormModel<ManualVisitValues>({ date: today, time: "09:30", reason: "" }, (values) => {
    const errors: Record<string, string> = {};
    if (!values.date) errors.date = "Choose the arrival date.";
    else if (values.date > today) errors.date = "Choose today or an earlier date.";
    if (!values.time) errors.time = "Choose the arrival time.";
    if (values.reason.trim().length < 4) errors.reason = "Enter how you confirmed the auditor is on site.";
    return errors;
  });
  return (
    <FormOverlay
      form={form}
      title="Confirm the visit"
      description={`${facilityName}. Use this when the auditor could not check in from a phone.`}
      submitLabel="Confirm visit"
      onClose={onClose}
      onSubmit={() => form.submit((values) => confirmVisit(auditId, values), onSaved)}
    >
      <Section>
        <TextInput form={form} name="date" type="date" label="Arrival date" required max={today} />
        <SelectInput form={form} name="time" label="Arrival time" required options={ARRIVAL_TIMES} />
        <TextArea form={form} name="reason" label="Reason" required rows={3} placeholder="How you confirmed the auditor is on site" />
      </Section>
    </FormOverlay>
  );
}

type OfficeDialog =
  | { kind: "manual"; auditId: string; facilityName: string; today: string }
  | { kind: "fieldwork"; auditId: string }
  | { kind: "reject"; expense: ExpenseLine };

/** The decisions the office takes on visits and claims, ready to open from a list or from the audit. */
export function useOfficeDialogs() {
  const toast = useToast();
  const [dialog, setDialog] = useState<OfficeDialog | null>(null);
  const close = () => setDialog(null);
  const saved: Saved = (message) => {
    close();
    toast(message);
  };
  const run = async (work: Promise<{ ok: true; message: string } | { ok: false; error: string }>) => {
    const result = await work;
    close();
    toast(result.ok ? result.message : result.error, !result.ok);
  };

  return {
    manual: (auditId: string, facilityName: string, today: string) => setDialog({ kind: "manual", auditId, facilityName, today }),
    fieldwork: (auditId: string) => setDialog({ kind: "fieldwork", auditId }),
    reject: (expense: ExpenseLine) => setDialog({ kind: "reject", expense }),
    approve: (expense: ExpenseLine) => run(approveExpense(expense.id)),
    element:
      dialog?.kind === "manual" ? (
        <ManualVisitForm auditId={dialog.auditId} facilityName={dialog.facilityName} today={dialog.today} onClose={close} onSaved={saved} />
      ) : dialog?.kind === "fieldwork" ? (
        <ConfirmBox
          title="Confirm fieldwork is done?"
          description="Use this when the auditor has left the facility and could not check out."
          confirmLabel="Confirm fieldwork"
          reasonLabel="Reason you are confirming for the auditor"
          onConfirm={(reason) => run(confirmFieldwork(dialog.auditId, reason))}
          onClose={close}
        />
      ) : dialog?.kind === "reject" ? (
        <ConfirmBox
          title="Reject this expense?"
          description="The auditor sees your reason and can claim again."
          confirmLabel="Reject expense"
          danger
          reasonLabel="Reason"
          onConfirm={(reason) => run(rejectExpense(dialog.expense.id, reason))}
          onClose={close}
        />
      ) : null,
  };
}
