"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { FormOverlay, Section, SelectInput, TextArea, TextInput, useFormModel } from "@/components/fields";
import { ConfirmBox, useToast } from "@/components/overlay";
import { Note } from "@/components/ui";
import type { InvoiceCandidate } from "@/lib/client-types";
import { moneyIn } from "@/lib/format";
import { sign } from "../proformas/billing-model";
import { createInvoice, issueCreditNote } from "./actions";
import { REASON_LABELS, checkCreditNote, todayInIndia, type CreditNoteValues } from "./invoice-model";

/** The last check before an invoice number is used up. */
export function ConfirmInvoice({ proformaId, proformaNumber, onClose }: { proformaId: string; proformaNumber: string; onClose: () => void }) {
  const router = useRouter();
  const toast = useToast();
  return (
    <ConfirmBox
      title="Create the tax invoice?"
      description={`A tax invoice will be raised for ${proformaNumber}. The number is final and the invoice cannot be deleted, only credited.`}
      confirmLabel="Create invoice"
      onClose={onClose}
      onConfirm={async () => {
        const result = await createInvoice(proformaId);
        onClose();
        toast(result.ok ? result.message : result.error, !result.ok);
        if (result.ok) router.push(`/invoices/${result.data}`);
      }}
    />
  );
}

/** Picks the proforma to invoice, then asks once more (SRS FR-FIN-04). */
export function CreateInvoiceForm({ candidates, onClose }: { candidates: InvoiceCandidate[]; onClose: () => void }) {
  const [chosen, setChosen] = useState<InvoiceCandidate | null>(null);
  const form = useFormModel<{ proformaId: string }>({ proformaId: "" }, (values): Record<string, string> => (values.proformaId ? {} : { proformaId: "Choose the proforma." }));

  if (chosen) return <ConfirmInvoice proformaId={chosen.proformaId} proformaNumber={chosen.number} onClose={onClose} />;
  return (
    <FormOverlay
      form={form}
      title="Create a tax invoice"
      submitLabel="Create invoice"
      onClose={onClose}
      onSubmit={() =>
        form.submit(
          async (values) => ({ ok: true as const, message: "", data: values.proformaId }),
          (_, proformaId) => setChosen(candidates.find((item) => item.proformaId === proformaId) ?? null),
        )
      }
    >
      <Section>
        {candidates.length ? null : (
          <div className="f s12">
            <Note>No proforma is ready for a tax invoice. The advance has to be received, or a credit exception approved.</Note>
          </div>
        )}
        <SelectInput
          form={form}
          name="proformaId"
          label="Proforma"
          required
          span={12}
          hint="Paid proformas and approved credit exceptions without an invoice"
          options={candidates.map((item) => ({
            value: item.proformaId,
            label: `${item.number}, ${item.companyName}, ${item.facilityName} (${moneyIn(item.total, item.currency)})`,
          }))}
        />
      </Section>
    </FormOverlay>
  );
}

type Creditable = { id: string; number: string; currency: string; issuedOn: string; creditLimit: number };

/** Takes an amount off an invoice. An invoice is never edited or deleted (SRS FR-FIN-05). */
export function CreditNoteForm({ invoice, today, onClose, onSaved }: { invoice: Creditable; today?: string; onClose: () => void; onSaved: (message: string) => void }) {
  const now = today ?? todayInIndia();
  const form = useFormModel<CreditNoteValues>({ amount: "", issuedOn: now, reason: "", notes: "" }, (values) => checkCreditNote(values, invoice, now));
  return (
    <FormOverlay
      form={form}
      title="Create credit note"
      description={`Against ${invoice.number}`}
      submitLabel="Create credit note"
      onClose={onClose}
      onSubmit={() => form.submit((values) => issueCreditNote(invoice.id, values), onSaved)}
    >
      <Section>
        <TextInput
          form={form}
          name="amount"
          label="Amount with tax"
          required
          numeric
          prefix={sign(invoice.currency)}
          hint={`Up to ${moneyIn(invoice.creditLimit, invoice.currency)}`}
        />
        <TextInput form={form} name="issuedOn" type="date" label="Date" required min={invoice.issuedOn} max={now} />
        <SelectInput
          form={form}
          name="reason"
          label="Reason"
          required
          span={12}
          options={Object.entries(REASON_LABELS).map(([value, label]) => ({ value, label }))}
        />
        <TextArea form={form} name="notes" label="Notes" optional />
      </Section>
    </FormOverlay>
  );
}
