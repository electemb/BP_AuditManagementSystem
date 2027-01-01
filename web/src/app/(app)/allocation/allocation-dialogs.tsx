"use client";

import { useState } from "react";
import { Check, FormOverlay, MultiSelect, RadioCards, Section, SelectInput, TextArea, TextInput, useFormModel } from "@/components/fields";
import { ConfirmBox, Overlay, useToast } from "@/components/overlay";
import { Button, DescriptionList, Icon, Note, Panel } from "@/components/ui";
import { formatDate, plural } from "@/lib/format";
import type { AllocationDetail, Candidate, OfferLine } from "@/lib/scheduling-types";
import { recordReply, remindOffer, removeAuditor, sendOffer, setDates, withdrawOffer } from "./actions";
import {
  DECLINE_REASONS,
  EXPIRY_CHOICES,
  REPLY_CHANNELS,
  SEND_CHANNELS,
  checkDates,
  checkFee,
  dateValues,
  rangeText,
  type DateValues,
  type OfferValues,
  type ReplyValues,
} from "./allocation-model";

type Saved = (message: string) => void;

/** The communication type and the dates of an audit (SRS FR-SCH-01 to 04). */
export function DatesForm({ audit, onClose, onSaved }: { audit: AllocationDetail; onClose: () => void; onSaved: Saved }) {
  const form = useFormModel<DateValues>(dateValues(audit), (values) => checkDates(values, audit));
  const type = form.values.communication;
  const secret = type === "SemiAnnounced" || type === "Unannounced";
  return (
    <FormOverlay
      form={form}
      drawer
      title={audit.date.set ? "Change dates" : "Set audit dates"}
      description={`${audit.facilityName}, ${plural(audit.manDays, "man-day")}`}
      submitLabel="Save dates"
      onClose={onClose}
      onSubmit={() => form.submit((values) => setDates(audit.auditId, values), onSaved)}
    >
      <Section title="How is the client told?">
        <RadioCards
          form={form}
          name="communication"
          label="Communication type"
          required
          options={[
            { value: "Announced", label: "Announced", sub: "Client gets the exact date" },
            { value: "SemiAnnounced", label: "Semi-announced", sub: "Client gets a window only" },
            { value: "Unannounced", label: "Unannounced", sub: "Client gets no notice" },
          ]}
        />
      </Section>
      <Section title="Dates">
        {secret ? (
          <>
            <TextInput
              form={form}
              name="windowFrom"
              type="date"
              label="Date range from"
              required
              min={audit.today}
              hint={type === "SemiAnnounced" ? "Sent to the client. Offers show this range too." : "Shown to auditors on the offer. Never sent to the client or Sales."}
            />
            <TextInput form={form} name="windowTo" type="date" label="Date range to" required min={form.values.windowFrom || audit.today} />
          </>
        ) : null}
        <TextInput
          form={form}
          name="firstDay"
          type="date"
          label="First day on site"
          required
          min={secret && form.values.windowFrom ? form.values.windowFrom : audit.today}
          max={secret && form.values.windowTo ? form.values.windowTo : undefined}
        />
        {type === "Announced" ? <Check form={form} name="clientConfirmed" label="The client has already confirmed this date" /> : null}
      </Section>
      {secret ? (
        <Note kind="warn" icon="lock">
          {type === "Unannounced"
            ? "The exact date stays sealed for Admin, Sales, Finance, the Reviewer and the client until check-in."
            : "The exact day stays sealed for Admin, Sales and the client until check-in."}
        </Note>
      ) : null}
    </FormOverlay>
  );
}

/** What an offer tells the auditor: never the exact day of a semi-announced or unannounced audit. */
function OfferPreview({ audit }: { audit: AllocationDetail }) {
  const announced = audit.communication === "Announced";
  return (
    <Panel title="What the auditor sees">
      <DescriptionList
        items={[
          ["Client", audit.companyName],
          ["Location", [audit.facilityName, audit.city].filter(Boolean).join(", ")],
          ["Scheme", audit.schemeName],
          ["Man-days", audit.manDays],
          [announced ? "Date" : "Date range", announced ? formatDate(audit.date.firstDay) : rangeText(audit.date)],
        ]}
      />
      {announced ? null : (
        <p className="muted small" style={{ marginTop: 12 }}>
          The exact date appears only after they accept.
        </p>
      )}
    </Panel>
  );
}

/** Offers the audit to one auditor. The checks run again on the server before it goes out. */
export function SendOfferForm({ audit, candidate, onClose, onSaved }: { audit: AllocationDetail; candidate: Candidate; onClose: () => void; onSaved: Saved }) {
  const external = candidate.type === "External";
  const form = useFormModel<OfferValues>(
    { fee: external ? String(candidate.fee) : "", expiresInHours: String(audit.offerExpiryHours), channels: [...SEND_CHANNELS], note: "" },
    (values) => {
      const errors: Record<string, string> = {};
      const fee = checkFee(values.fee, external);
      if (fee) errors.fee = fee;
      if (!values.channels.length) errors.channels = "Select at least one way to send the offer.";
      return errors;
    },
  );
  // The organisation's own expiry time stays on offer even when it is not one of the usual three.
  const hours = [...new Set([...EXPIRY_CHOICES, audit.offerExpiryHours])].sort((a, b) => a - b);
  return (
    <FormOverlay
      form={form}
      title={`Send offer to ${candidate.name}`}
      description="The conflict check ran again just now and passed."
      submitLabel="Send offer"
      onClose={onClose}
      onSubmit={() => form.submit((values) => sendOffer(audit.auditId, candidate.auditorId, external, values), onSaved)}
    >
      <div className="stack">
        <OfferPreview audit={audit} />
        <Section>
          {external ? <TextInput form={form} name="fee" label="Fee" required numeric prefix="₹" hint="Fixed when they accept" /> : null}
          <SelectInput
            form={form}
            name="expiresInHours"
            label="Offer expires after"
            required
            placeholder={null}
            options={hours.map((value) => ({ value: String(value), label: `${value} hours` }))}
          />
          <MultiSelect form={form} name="channels" label="Send by" required span={12} options={SEND_CHANNELS} />
          <TextArea form={form} name="note" label="Note to the auditor" optional span={12} />
        </Section>
      </div>
    </FormOverlay>
  );
}

/** Every eligibility check for one auditor, passed or not. */
export function RulesBox({ audit, candidate, onClose }: { audit: AllocationDetail; candidate: Candidate; onClose: () => void }) {
  return (
    <Overlay title={candidate.name} description={`Eligibility for ${audit.number}`} onClose={onClose} footer={<Button onClick={onClose}>Close</Button>}>
      <div className="li">
        {candidate.rules.map((rule) => (
          <div key={rule.rule}>
            <span className={rule.passed ? "ok-t" : "bad-t"}>
              <Icon name={rule.passed ? "circle-check" : "circle-x"} />
            </span>
            <span className="cell">
              <b>{rule.rule}</b>
              <small>{rule.detail}</small>
            </span>
          </div>
        ))}
      </div>
    </Overlay>
  );
}

/** A stopgap until auditors have their own sign-in: the auditor answers outside the system and Operations records it. */
function ReplyForm({ offer, onClose, onSaved }: { offer: OfferLine; onClose: () => void; onSaved: Saved }) {
  const form = useFormModel<ReplyValues>({ reply: "", channel: "", conflictConfirmed: false, reason: "" }, (values) => {
    const errors: Record<string, string> = {};
    if (!values.reply) errors.reply = "Choose the reply.";
    if (!values.channel) errors.channel = "Select how they replied.";
    if (values.reply === "Accepted" && !values.conflictConfirmed) errors.conflictConfirmed = "Ask about conflicts before you accept.";
    if (values.reply === "Declined" && !values.reason) errors.reason = "Select the reason.";
    return errors;
  });
  return (
    <FormOverlay
      form={form}
      title={`Record ${offer.auditorName}’s reply`}
      description={`${offer.auditNumber}, ${offer.facilityName}`}
      submitLabel="Save reply"
      onClose={onClose}
      onSubmit={() => form.submit((values) => recordReply(offer.id, values), onSaved)}
    >
      <Section>
        <RadioCards
          form={form}
          name="reply"
          label="Reply"
          required
          options={[
            { value: "Accepted", label: "Accepted", sub: "The audit is scheduled" },
            { value: "Declined", label: "Declined", sub: "Choose another auditor" },
          ]}
        />
        <SelectInput form={form} name="channel" label="How did they reply?" required span={12} options={REPLY_CHANNELS} />
        {form.values.reply === "Accepted" ? <Check form={form} name="conflictConfirmed" label="They confirmed no conflict of interest with this client" required /> : null}
        {form.values.reply === "Declined" ? <SelectInput form={form} name="reason" label="Reason" required span={12} options={DECLINE_REASONS} /> : null}
      </Section>
    </FormOverlay>
  );
}

type OfferDialog = { kind: "reply" | "withdraw" | "remove"; offer: OfferLine };

/**
 * What can be done to an offer once it is out: remind, record the reply, withdraw it, or take
 * the auditor off again. Allocation and the offers list both use it.
 */
export function useOfferDialogs() {
  const toast = useToast();
  const [dialog, setDialog] = useState<OfferDialog | null>(null);
  const close = () => setDialog(null);
  const saved: Saved = (message) => {
    close();
    toast(message);
  };

  async function run(action: Promise<{ ok: true; message: string } | { ok: false; error: string }>) {
    const result = await action;
    toast(result.ok ? result.message : result.error, !result.ok);
  }

  const offer = dialog?.offer;
  const element = !dialog || !offer ? null : dialog.kind === "reply" ? (
    <ReplyForm offer={offer} onClose={close} onSaved={saved} />
  ) : dialog.kind === "withdraw" ? (
    <ConfirmBox
      title="Withdraw this offer?"
      description={`${offer.auditorName} will no longer see it.`}
      confirmLabel="Withdraw offer"
      danger
      onConfirm={() => run(withdrawOffer(offer.id))}
      onClose={close}
    />
  ) : (
    <ConfirmBox
      title="Reassign this audit?"
      description={`${offer.auditorName} loses access at once, and the audit returns to allocation.`}
      confirmLabel="Remove auditor"
      reasonLabel="Reason"
      danger
      onConfirm={(reason) => run(removeAuditor(offer.id, reason))}
      onClose={close}
    />
  );

  return {
    remind: (line: OfferLine) => void run(remindOffer(line.id)),
    reply: (line: OfferLine) => setDialog({ kind: "reply", offer: line }),
    withdraw: (line: OfferLine) => setDialog({ kind: "withdraw", offer: line }),
    remove: (line: OfferLine) => setDialog({ kind: "remove", offer: line }),
    element,
  };
}
