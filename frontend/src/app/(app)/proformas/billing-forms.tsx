"use client";

import { MODE_LABELS } from "@/components/documents";
import { FileInput, FormOverlay, Section, SelectInput, TextArea, TextInput, useFormModel } from "@/components/fields";
import { Note } from "@/components/ui";
import type { PayableProforma, PaymentOptions, ProformaListItem } from "@/lib/client-types";
import { moneyIn } from "@/lib/format";
import { approveCreditException, changeAdvance, recordPayment } from "./actions";
import {
  FILE_HELP,
  accountFor,
  advanceOf,
  checkAdvance,
  checkCredit,
  checkPayment,
  creditFormData,
  paymentFormData,
  paymentValues,
  sign,
  type AdvanceValues,
  type CreditValues,
  type PaymentValues,
} from "./billing-model";

type Saved = (message: string) => void;

const proformaOption = (proforma: PayableProforma) => ({
  value: proforma.id,
  label: `${proforma.number}, ${proforma.companyName}, ${proforma.facilityName} (${moneyIn(proforma.due, proforma.currency)} due)`,
});

/** Money received against a proforma. Part payments are allowed (SRS FR-FIN-02). */
export function PaymentForm({ options, proformaId, onClose, onSaved }: { options: PaymentOptions; proformaId?: string; onClose: () => void; onSaved: Saved }) {
  const { proformas, bankAccounts, today } = options;
  const form = useFormModel<PaymentValues>(
    paymentValues(proformas.find((item) => item.id === proformaId), bankAccounts, today),
    (values) => checkPayment(values, proformas, today),
  );
  const proforma = proformas.find((item) => item.id === form.values.proformaId);
  const accounts = bankAccounts.filter((account) => !proforma || account.currency === proforma.currency);

  function pick(id: string) {
    const chosen = proformas.find((item) => item.id === id);
    form.patch({ proformaId: id, amount: chosen ? String(chosen.due) : "", bankAccountId: accountFor(bankAccounts, chosen?.currency) });
  }

  return (
    <FormOverlay
      form={form}
      drawer
      title="Record payment"
      description="Part payments are allowed."
      submitLabel="Record payment"
      onClose={onClose}
      onSubmit={() => form.submit((values) => recordPayment(paymentFormData(values)), onSaved)}
    >
      <Section>
        {proformas.length ? null : (
          <div className="f s12">
            <Note>No proforma has anything left to pay.</Note>
          </div>
        )}
        {bankAccounts.length ? null : (
          <div className="f s12">
            <Note kind="warn">No bank account is set up yet. An Admin adds them in Organisation settings.</Note>
          </div>
        )}
        <SelectInput form={form} name="proformaId" label="Proforma" required span={12} options={proformas.map(proformaOption)} onPick={pick} />
        <TextInput form={form} name="amount" label="Amount received" required numeric prefix={sign(proforma?.currency ?? "INR")} />
        <TextInput form={form} name="receivedOn" type="date" label="Date received" required max={today} />
        <SelectInput
          form={form}
          name="mode"
          label="Mode"
          required
          placeholder={null}
          options={options.modes.map((mode) => ({ value: mode, label: MODE_LABELS[mode] }))}
        />
        <TextInput form={form} name="reference" label="UTR or reference" required />
        <SelectInput
          form={form}
          name="bankAccountId"
          label="Bank account"
          required
          span={12}
          options={accounts.map((account) => ({ value: account.id, label: `${account.bankName} (${account.currency})` }))}
        />
        <FileInput form={form} name="file" label="Bank advice" optional help={FILE_HELP} />
      </Section>
    </FormOverlay>
  );
}

/** Finance's approval to schedule an audit before the advance is paid (SRS FR-FIN-03). */
export function CreditForm({ options, proformaId, onClose, onSaved }: { options: PaymentOptions; proformaId?: string; onClose: () => void; onSaved: Saved }) {
  const waiting = options.proformas.filter((item) => item.awaitingAdvance);
  const form = useFormModel<CreditValues>({ proformaId: proformaId ?? "", payBy: "", reason: "", file: null }, (values) => checkCredit(values, options.today));
  return (
    <FormOverlay
      form={form}
      title="Approve a credit exception"
      description="Lets an audit be scheduled before the advance is paid."
      submitLabel="Approve exception"
      onClose={onClose}
      onSubmit={() => form.submit((values) => approveCreditException(values.proformaId, creditFormData(values)), onSaved)}
    >
      <Section>
        {waiting.length ? null : (
          <div className="f s12">
            <Note>No proforma is waiting for its advance.</Note>
          </div>
        )}
        <SelectInput form={form} name="proformaId" label="Proforma" required span={12} options={waiting.map(proformaOption)} />
        <TextInput form={form} name="payBy" type="date" label="Client will pay by" required min={options.today} />
        <FileInput form={form} name="file" label="Purchase order or approval" optional help={FILE_HELP} />
        <TextArea form={form} name="reason" label="Reason" required />
      </Section>
    </FormOverlay>
  );
}

/** The advance can change until the first payment arrives (SRS FR-FIN-01). */
export function AdvanceForm({ proforma, total, onClose, onSaved }: { proforma: ProformaListItem; total: number; onClose: () => void; onSaved: Saved }) {
  const form = useFormModel<AdvanceValues>({ advancePercent: String(proforma.advancePercent), dueOn: proforma.dueOn }, (values) => checkAdvance(values, proforma.issuedOn));
  const percent = Number(form.values.advancePercent);
  return (
    <FormOverlay
      form={form}
      title="Edit advance"
      description={proforma.number}
      submitLabel="Save"
      onClose={onClose}
      onSubmit={() => form.submit((values) => changeAdvance(proforma.id, values), onSaved)}
    >
      <Section>
        <TextInput form={form} name="advancePercent" label="Advance" required numeric prefix="%" />
        <TextInput form={form} name="dueOn" type="date" label="Due date" required min={proforma.issuedOn} />
        <div className="f s12">
          <Note>
            Amount due: <b>{moneyIn(Number.isFinite(percent) ? advanceOf(total, percent) : 0, proforma.currency)}</b> of {moneyIn(total, proforma.currency)}
          </Note>
        </div>
      </Section>
    </FormOverlay>
  );
}
