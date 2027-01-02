"use client";

import { useState } from "react";
import { Masked } from "@/components/data";
import { FormOverlay, Section, SelectInput, TextInput, useFormModel } from "@/components/fields";
import { Overlay, useToast } from "@/components/overlay";
import { Button, DescriptionList, Empty, Note, Panel, Pill } from "@/components/ui";
import { formatDate, money, plural } from "@/lib/format";
import type { PayableDetail } from "@/lib/scheduling-types";
import { revealAuditor } from "../auditors/actions";
import { ExpenseRow } from "../visits/visit-parts";
import { approvePayable, loadPayable, recordPayout, type PayeeBank } from "./actions";
import { MODES, STATUS_LABEL, checkPayout, payoutValues } from "./payable-model";

function Totals({ fee, expenses, tax, label }: { fee: number; expenses: number; tax: number; label: string }) {
  return (
    <div className="tot">
      <div>
        <span className="soft">Fee</span>
        <span className="num">{money(fee)}</span>
      </div>
      <div>
        <span className="soft">Expenses</span>
        <span className="num">{money(expenses)}</span>
      </div>
      <div>
        <span className="soft">Tax deducted</span>
        <span className="num">-{money(tax)}</span>
      </div>
      <div className="big">
        <span>{label}</span>
        <span className="num">{money(fee + expenses - tax)}</span>
      </div>
    </div>
  );
}

function PayoutForm({ detail, onClose, onSaved }: { detail: PayableDetail; onClose: () => void; onSaved: (message: string) => void }) {
  const { payable } = detail;
  const form = useFormModel(payoutValues(detail), (values) => checkPayout(values, detail));
  return (
    <FormOverlay
      form={form}
      title="Record payment to auditor"
      description={`${payable.auditorName}, ${payable.auditNumber}. The money is sent from your bank; this only records it.`}
      submitLabel="Record payment"
      onClose={onClose}
      onSubmit={() => form.submit((values) => recordPayout(payable.id, values), onSaved)}
    >
      <Section>
        <div className="f s12">
          <Totals fee={payable.fee} expenses={payable.expenses} tax={Number(form.values.taxDeducted) || 0} label="Pay" />
        </div>
        <TextInput
          form={form}
          name="taxDeducted"
          numeric
          label="Tax deducted"
          hint={payable.fee ? "Suggested at 10% of the fee. Confirm the rate with your accountant." : "Expenses are paid back in full."}
        />
        <TextInput form={form} name="paidOn" type="date" label="Payment date" required min={payable.raisedOn} max={detail.today} />
        <SelectInput form={form} name="mode" label="Mode" required options={MODES} />
        <TextInput form={form} name="reference" label="UTR or reference" required />
      </Section>
    </FormOverlay>
  );
}

function PayableDrawer({
  detail,
  bank,
  busy,
  onApprove,
  onPay,
  onClose,
}: {
  detail: PayableDetail;
  bank: PayeeBank;
  busy: boolean;
  onApprove: () => void;
  onPay: () => void;
  onClose: () => void;
}) {
  const { payable, can } = detail;
  const waiting = payable.waitingClaims;
  const items: [string, React.ReactNode][] = [
    ["Audit", payable.auditNumber],
    ["Client", payable.companyName],
    ["Facility", payable.facilityName],
    ["Man-days", detail.manDays],
    ["Rate now", detail.rate === null ? "Employee, no fee" : `${money(detail.rate)} ${detail.perAudit ? "per audit" : "per day"}`],
    ["Raised", formatDate(payable.raisedOn)],
  ];
  if (can.pay && payable.external) {
    items.push([
      "Bank account",
      bank ? (
        <Masked
          key="bank"
          value={bank.accountNumber}
          label={`the account number of ${payable.auditorName}`}
          canReveal={bank.canReveal}
          onReveal={(reason) => revealAuditor(payable.auditorId, "account", reason)}
        />
      ) : (
        "Not on file"
      ),
    ]);
    if (bank) items.push(["IFSC", <span key="ifsc" className="num">{bank.ifsc}</span>]);
  }
  if (payable.paidOn) items.push([payable.reference ? "Paid on" : "Settled on", formatDate(payable.paidOn)]);
  if (detail.mode) items.push(["Mode", MODES.find((mode) => mode.value === detail.mode)?.label ?? detail.mode]);
  if (payable.reference) items.push(["Reference", payable.reference]);

  return (
    <Overlay
      drawer
      title={payable.auditorName}
      description={
        <>
          {payable.number} <Pill>{STATUS_LABEL[payable.status]}</Pill>
        </>
      }
      onClose={onClose}
      footer={
        <>
          <Button onClick={onClose}>Close</Button>
          {can.approve && payable.status === "Raised" ? (
            <Button kind="p" disabled={busy || waiting > 0} title={waiting ? "An expense is not decided yet" : undefined} onClick={onApprove}>
              Approve
            </Button>
          ) : null}
          {can.pay && payable.status === "Approved" ? (
            <Button kind="p" onClick={onPay}>
              Record payment
            </Button>
          ) : null}
        </>
      }
    >
      <div className="bd stack">
        {waiting ? <Note kind="warn">{`${plural(waiting, "expense")} not decided yet. Approve or reject ${waiting === 1 ? "it" : "them"} under Visits and expenses first.`}</Note> : null}
        <DescriptionList items={items} />
        <Panel title="Expenses" raw>
          {detail.claims.length ? (
            <div className="li">
              {detail.claims.map((claim) => (
                <ExpenseRow key={claim.id} expense={claim} />
              ))}
            </div>
          ) : (
            <Empty icon="receipt" title="No expenses" description="None were claimed for this audit." />
          )}
        </Panel>
        <Totals fee={payable.fee} expenses={payable.expenses} tax={payable.taxDeducted} label="Net" />
      </div>
    </Overlay>
  );
}

/** The details, the approval and the payment of one payable. */
export function usePayableDialogs() {
  const toast = useToast();
  const [open, setOpen] = useState<{ detail: PayableDetail; bank: PayeeBank; paying: boolean } | null>(null);
  const [busy, setBusy] = useState(false);
  const close = () => setOpen(null);

  async function view(id: string, paying = false) {
    const loaded = await loadPayable(id);
    if (loaded.ok) setOpen({ ...loaded.data, paying });
    else toast(loaded.error, true);
  }

  async function approve(id: string) {
    setBusy(true);
    const result = await approvePayable(id);
    setBusy(false);
    toast(result.ok ? result.message : result.error, !result.ok);
    if (result.ok) close();
  }

  return {
    view,
    approve,
    element: !open ? null : open.paying ? (
      <PayoutForm
        detail={open.detail}
        onClose={close}
        onSaved={(message) => {
          close();
          toast(message);
        }}
      />
    ) : (
      <PayableDrawer
        detail={open.detail}
        bank={open.bank}
        busy={busy}
        onApprove={() => void approve(open.detail.payable.id)}
        onPay={() => setOpen({ ...open, paying: true })}
        onClose={close}
      />
    ),
  };
}

