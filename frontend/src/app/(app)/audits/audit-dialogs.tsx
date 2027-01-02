"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { FormOverlay, Section, SelectInput, TextArea, TextInput, narrowForm, useFormModel, type FormModel } from "@/components/fields";
import { ConfirmBox, useToast } from "@/components/overlay";
import { plural } from "@/lib/format";
import type { AuditDetail } from "@/lib/scheduling-types";
import { DateSections } from "../allocation/allocation-dialogs";
import { checkDates, type DateValues } from "../allocation/allocation-model";
import { cancelAudit, loadAudit, reassignAudit, rescheduleAudit } from "./actions";
import { checkTerms, rescheduleValues, type CancelValues, type RescheduleValues } from "./audit-model";

type Saved = (message: string) => void;

function Terms({ form, who, options, charge, hint }: { form: FormModel<CancelValues>; who: string; options: string[]; charge: string; hint?: string }) {
  return (
    <>
      <SelectInput form={form} name="requestedBy" label={who} required options={options} />
      <TextInput form={form} name="charge" label={charge} numeric prefix="₹" optional hint="Passed to Finance" />
      <TextArea form={form} name="reason" label="Reason" required span={12} hint={hint} />
    </>
  );
}

function RescheduleForm({ audit, onClose, onSaved }: { audit: AuditDetail; onClose: () => void; onSaved: Saved }) {
  const form = useFormModel<RescheduleValues>(rescheduleValues(audit), (values) => ({ ...checkDates(values, audit), ...checkTerms(values) }));
  const secret = form.values.communication === "SemiAnnounced" || form.values.communication === "Unannounced";
  return (
    <FormOverlay
      form={form}
      drawer
      title={`Reschedule ${audit.number}`}
      description={`${audit.facility.name}, ${plural(audit.manDays, "man-day")}`}
      submitLabel="Reschedule"
      onClose={onClose}
      onSubmit={() => form.submit((values) => rescheduleAudit(audit.auditId, values), onSaved)}
    >
      <DateSections form={narrowForm<DateValues, RescheduleValues>(form)} today={audit.today} />
      <Section title="Reason">
        <Terms
          form={narrowForm<CancelValues, RescheduleValues>(form)}
          who="Requested by"
          options={["Client", "Auditor", "Consultancy"]}
          charge="Charge under the agreement"
          hint={secret ? "Do not write the date here" : undefined}
        />
      </Section>
    </FormOverlay>
  );
}

function CancelForm({ auditId, number, onClose, onSaved }: { auditId: string; number: string; onClose: () => void; onSaved: Saved }) {
  const form = useFormModel<CancelValues>({ requestedBy: "", charge: "", reason: "" }, checkTerms);
  return (
    <FormOverlay
      form={form}
      title={`Cancel ${number}?`}
      description="Any open offer is withdrawn and the auditor loses the audit. This cannot be reversed."
      submitLabel="Cancel audit"
      onClose={onClose}
      onSubmit={() => form.submit((values) => cancelAudit(auditId, values), onSaved)}
    >
      <Section>
        <Terms form={form} who="Cancelled by" options={["Client", "Consultancy", "Scheme"]} charge="Cancellation charge" />
      </Section>
    </FormOverlay>
  );
}

type Subject = { auditId: string; number: string; auditorName: string | null };
type Dialog = { kind: "reschedule"; audit: AuditDetail } | { kind: "cancel" | "reassign"; audit: Subject };

/** What Operations can do to an audit before the visit, ready to open from the list or from the audit. */
export function useAuditDialogs() {
  const toast = useToast();
  const router = useRouter();
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const close = () => setDialog(null);
  const saved: Saved = (message) => {
    close();
    toast(message);
  };

  return {
    reschedule: (audit: AuditDetail) => setDialog({ kind: "reschedule", audit }),
    /** From the list, which does not hold the dates as the form needs them. */
    rescheduleById: async (auditId: string) => {
      const result = await loadAudit(auditId);
      if (!result.ok) toast(result.error, true);
      else if (!result.data.can.reschedule) toast("This audit can no longer be rescheduled.", true);
      else setDialog({ kind: "reschedule", audit: result.data });
    },
    cancel: (audit: Subject) => setDialog({ kind: "cancel", audit }),
    reassign: (audit: Subject) => setDialog({ kind: "reassign", audit }),
    element: !dialog ? null : dialog.kind === "reschedule" ? (
      <RescheduleForm audit={dialog.audit} onClose={close} onSaved={saved} />
    ) : dialog.kind === "cancel" ? (
      <CancelForm auditId={dialog.audit.auditId} number={dialog.audit.number} onClose={close} onSaved={saved} />
    ) : (
      <ConfirmBox
        title="Reassign this audit?"
        description={`${dialog.audit.auditorName ?? "The auditor"} loses access at once, and the audit returns to allocation.`}
        confirmLabel="Remove auditor"
        reasonLabel="Reason"
        danger
        onConfirm={async (reason) => {
          const result = await reassignAudit(dialog.audit.auditId, reason);
          toast(result.ok ? result.message : result.error, !result.ok);
          if (result.ok) router.push(`/allocation/${dialog.audit.auditId}`);
        }}
        onClose={close}
      />
    ),
  };
}
