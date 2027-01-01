"use client";

import { useRouter } from "next/navigation";
import { Check, FormOverlay, RadioCards, Section, SelectInput, TextArea, TextInput, useFormModel } from "@/components/fields";
import { ConfirmBox, useToast } from "@/components/overlay";
import type { ClientOptions, Lead, LeadStage } from "@/lib/client-types";
import { addDays, formatDate, todayIso } from "@/lib/format";
import { assignLeads, deleteLead, logActivity, moveFollowUp, saveLead, type ActivityInput, type LeadInput } from "./actions";

export const STAGES: LeadStage[] = ["New", "Contacted", "Qualified", "Converted", "Lost"];
export const isOpen = (lead: Lead) => lead.stage !== "Converted" && lead.stage !== "Lost";

export function schemeName(options: ClientOptions, code: string | null): string {
  return options.schemes.find((scheme) => scheme.code === code)?.name ?? code ?? "";
}

export type LeadDialog =
  | { kind: "add" }
  | { kind: "edit"; lead: Lead }
  | { kind: "activity"; lead: Lead }
  | { kind: "move"; lead: Lead }
  | { kind: "delete"; lead: Lead }
  | { kind: "assign"; ids: string[]; done: () => void };

/** Every dialog a lead screen can open. The screen only says which one. */
export function LeadDialogs({
  dialog,
  options,
  userId,
  onClose,
  afterDelete,
}: {
  dialog: LeadDialog | null;
  options: ClientOptions;
  userId: string;
  onClose: () => void;
  /** Where to go once the lead on screen no longer exists. */
  afterDelete?: string;
}) {
  const toast = useToast();
  const router = useRouter();
  const saved = (message: string) => {
    onClose();
    toast(message);
  };

  switch (dialog?.kind) {
    case "add":
      return <LeadForm options={options} userId={userId} onClose={onClose} onSaved={saved} />;
    case "edit":
      return <LeadForm lead={dialog.lead} options={options} userId={userId} onClose={onClose} onSaved={saved} />;
    case "activity":
      return <ActivityForm lead={dialog.lead} onClose={onClose} onSaved={saved} />;
    case "move":
      return <MoveFollowUp lead={dialog.lead} onClose={onClose} onSaved={saved} />;
    case "assign":
      return (
        <AssignOwner
          ids={dialog.ids}
          options={options}
          onClose={onClose}
          onSaved={(message) => {
            dialog.done();
            saved(message);
          }}
        />
      );
    case "delete":
      return (
        <ConfirmBox
          title={`Delete ${dialog.lead.businessName}?`}
          description="The lead and its activity will be removed. This cannot be undone."
          confirmLabel="Delete lead"
          danger
          onClose={onClose}
          onConfirm={async () => {
            const result = await deleteLead(dialog.lead.id);
            toast(result.ok ? result.message : result.error, !result.ok);
            if (result.ok && afterDelete) router.push(afterDelete);
          }}
        />
      );
    default:
      return null;
  }
}

function LeadForm({ lead, options, userId, onClose, onSaved }: { lead?: Lead; options: ClientOptions; userId: string; onClose: () => void; onSaved: (message: string) => void }) {
  const today = todayIso();
  const form = useFormModel<LeadInput>(
    lead
      ? {
          businessName: lead.businessName,
          schemeCode: lead.schemeCode ?? "",
          source: lead.source ?? "",
          country: lead.country ?? "",
          city: lead.city ?? "",
          workers: lead.workers?.toString() ?? "",
          estimatedValue: lead.estimatedValue?.toString() ?? "",
          contactName: lead.contactName ?? "",
          jobTitle: lead.jobTitle ?? "",
          phone: lead.phone,
          email: lead.email,
          consent: true,
          ownerId: lead.ownerId ?? "",
          stage: lead.stage,
          lostReason: lead.lostReason ?? "",
          nextFollowUpOn: lead.nextFollowUpOn ?? "",
          notes: lead.notes ?? "",
        }
      : {
          businessName: "",
          schemeCode: "",
          source: "",
          country: "India",
          city: "",
          workers: "",
          estimatedValue: "",
          contactName: "",
          jobTitle: "",
          phone: "",
          email: "",
          consent: false,
          ownerId: options.owners.some((owner) => owner.id === userId) ? userId : (options.owners[0]?.id ?? ""),
          stage: "New",
          lostReason: "",
          nextFollowUpOn: addDays(today, 2),
          notes: "",
        },
    (values) => {
      const errors: Record<string, string> = {};
      if (!values.consent) errors.consent = "Consent is needed before personal details are saved.";
      if (values.workers && !(Number(values.workers) >= 1)) errors.workers = "Enter a number of workers, 1 or more.";
      if (values.estimatedValue && !(Number(values.estimatedValue.replace(/,/g, "")) >= 0)) errors.estimatedValue = "Enter an amount in rupees.";
      return errors;
    },
  );
  const lost = form.values.stage === "Lost";
  const schemes = options.schemes.filter((scheme) => scheme.isLive || scheme.code === lead?.schemeCode);

  return (
    <FormOverlay
      drawer
      form={form}
      title={lead ? "Edit lead" : "Add lead"}
      description={lead ? lead.businessName : "Record who asked and when to call back."}
      submitLabel={lead ? "Save changes" : "Add lead"}
      onClose={onClose}
      onSubmit={() => form.submit((values) => saveLead(lead?.id ?? null, values), onSaved)}
    >
      <Section title="Business">
        <TextInput form={form} name="businessName" label="Business name" span={12} required placeholder="As the client uses it" />
        <SelectInput form={form} name="schemeCode" label="Scheme of interest" required options={schemes.map((scheme) => ({ value: scheme.code, label: scheme.name }))} />
        <SelectInput form={form} name="source" label="Source" required options={options.leadSources} />
        <SelectInput form={form} name="country" label="Country" required options={options.countries} />
        <TextInput form={form} name="city" label="City" required />
        <TextInput form={form} name="workers" label="Number of workers" numeric hint="Used to estimate man-days" />
        <TextInput form={form} name="estimatedValue" label="Estimated value" numeric prefix={"\u20B9"} />
      </Section>
      <Section title="Contact">
        <TextInput form={form} name="contactName" label="Contact name" required />
        <TextInput form={form} name="jobTitle" label="Job title" />
        <TextInput form={form} name="phone" label="Mobile number" type="tel" required placeholder="+91 98765 43210" hint={lead ? "Leave as it is to keep the saved number" : undefined} />
        <TextInput form={form} name="email" label="Email" type="email" placeholder="name@company.com" />
        {lead ? null : (
          <Check
            form={form}
            name="consent"
            label="The contact agreed to us keeping their details for this enquiry"
            required
            hint={`Recorded with privacy notice ${options.privacyNoticeVersion}, the time and your name`}
          />
        )}
      </Section>
      <Section title="Ownership and next step">
        <SelectInput form={form} name="ownerId" label="Owner" required options={options.owners.map((owner) => ({ value: owner.id, label: owner.name }))} />
        <SelectInput form={form} name="stage" label="Stage" required placeholder={null} options={STAGES.filter((stage) => stage !== "Converted" || lead?.stage === "Converted")} />
        {lost ? (
          <SelectInput form={form} name="lostReason" label="Why was it lost?" required options={options.lostReasons} />
        ) : (
          <TextInput form={form} name="nextFollowUpOn" label="Next follow-up" type="date" required min={lead ? undefined : today} />
        )}
        <TextArea form={form} name="notes" label="Notes" optional />
      </Section>
    </FormOverlay>
  );
}

function ActivityForm({ lead, onClose, onSaved }: { lead: Lead; onClose: () => void; onSaved: (message: string) => void }) {
  const today = todayIso();
  const form = useFormModel<ActivityInput>({ type: "Call", occurredOn: today, nextFollowUpOn: "", stage: "", summary: "" }, (values) => {
    const errors: Record<string, string> = {};
    if (!values.occurredOn) errors.occurredOn = "Choose the date.";
    if (!values.summary.trim()) errors.summary = "Say what happened.";
    return errors;
  });
  const open = isOpen(lead);

  return (
    <FormOverlay
      form={form}
      title="Log activity"
      description={lead.businessName}
      submitLabel="Log activity"
      onClose={onClose}
      onSubmit={() => form.submit((values) => logActivity(lead.id, values), onSaved)}
    >
      <Section>
        <RadioCards form={form} name="type" label="Type" options={["Call", "Meeting", "Note"].map((type) => ({ value: type, label: type }))} />
        <TextInput form={form} name="occurredOn" label="Date" type="date" required max={today} />
        {open ? <TextInput form={form} name="nextFollowUpOn" label="Next follow-up" type="date" min={today} /> : null}
        {open ? (
          <SelectInput form={form} name="stage" label="Move lead to" span={12} placeholder={`Keep at ${lead.stage}`} options={["New", "Contacted", "Qualified"]} />
        ) : null}
        <TextArea form={form} name="summary" label="What happened" required />
      </Section>
    </FormOverlay>
  );
}

function MoveFollowUp({ lead, onClose, onSaved }: { lead: Lead; onClose: () => void; onSaved: (message: string) => void }) {
  const today = todayIso();
  const form = useFormModel({ date: lead.nextFollowUpOn && lead.nextFollowUpOn > today ? lead.nextFollowUpOn : today }, (values) =>
    values.date >= today ? {} : ({ date: "Choose today or a later date." } as Record<string, string>),
  );
  return (
    <FormOverlay
      form={form}
      size="sm"
      title="Move follow-up"
      description={lead.businessName}
      submitLabel="Move"
      onClose={onClose}
      onSubmit={() =>
        form.submit(
          (values) => moveFollowUp(lead.id, values.date),
          () => onSaved(`Follow-up moved to ${formatDate(form.values.date)}`),
        )
      }
    >
      <Section>
        <TextInput form={form} name="date" label="New date" type="date" span={12} required min={today} />
      </Section>
    </FormOverlay>
  );
}

function AssignOwner({ ids, options, onClose, onSaved }: { ids: string[]; options: ClientOptions; onClose: () => void; onSaved: (message: string) => void }) {
  const form = useFormModel({ ownerId: "" }, (values) => (values.ownerId ? {} : ({ ownerId: "Choose an owner." } as Record<string, string>)));
  return (
    <FormOverlay
      form={form}
      size="sm"
      title={`Assign ${ids.length} ${ids.length === 1 ? "lead" : "leads"}`}
      submitLabel="Assign"
      onClose={onClose}
      onSubmit={() =>
        form.submit((values) => assignLeads(ids, values.ownerId, options.owners.find((owner) => owner.id === values.ownerId)?.name ?? ""), onSaved)
      }
    >
      <Section>
        <SelectInput form={form} name="ownerId" label="New owner" span={12} required options={options.owners.map((owner) => ({ value: owner.id, label: owner.name }))} />
      </Section>
    </FormOverlay>
  );
}
