"use client";

import { useState } from "react";
import { FormOverlay, Section, SelectInput, TextInput, useFormModel } from "@/components/fields";
import { ConfirmBox, useToast } from "@/components/overlay";
import { Button, Icon, Panel } from "@/components/ui";
import type { BankAccount } from "@/lib/client-types";
import { deleteBankAccount, saveBankAccount } from "./bank-actions";

export type BankValues = { bankName: string; accountName: string; accountNumber: string; ifsc: string; swift: string; currency: string };

const CURRENCIES = [
  { value: "INR", label: "Indian rupees (INR)" },
  { value: "USD", label: "US dollars (USD)" },
];

function check(values: BankValues): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!values.bankName.trim()) errors.bankName = "Enter the bank and branch.";
  if (!values.accountName.trim()) errors.accountName = "Enter the name on the account.";
  if (!/^[0-9A-Za-z]{6,34}$/.test(values.accountNumber.trim())) errors.accountNumber = "Enter 6 to 34 letters and digits, with no spaces.";
  const ifsc = values.ifsc.trim();
  const swift = values.swift.trim();
  if (values.currency === "INR" && !/^[A-Za-z]{4}0[A-Za-z0-9]{6}$/.test(ifsc)) errors.ifsc = "Enter an IFSC like SBIN0001234.";
  if ((values.currency === "USD" || swift) && !/^[A-Za-z0-9]{8}([A-Za-z0-9]{3})?$/.test(swift)) errors.swift = "Enter a SWIFT code of 8 or 11 characters.";
  return errors;
}

/** The organisation's own bank accounts: printed on proformas and chosen when a payment is recorded. */
export function BankAccounts({ accounts, canEdit }: { accounts: BankAccount[]; canEdit: boolean }) {
  const toast = useToast();
  const [editing, setEditing] = useState<BankAccount | "new" | null>(null);
  const [deleting, setDeleting] = useState<BankAccount | null>(null);
  return (
    <>
      <Panel
        title="Bank accounts"
        description="Printed on proformas under Pay to, and chosen when a payment is recorded."
        raw
        right={
          canEdit ? (
            <Button small icon="plus" onClick={() => setEditing("new")}>
              Add bank account
            </Button>
          ) : null
        }
      >
        {accounts.length ? (
          <div className="tw">
            <table className="g cards">
              <thead>
                <tr>
                  <th>Bank and branch</th>
                  <th>Name on the account</th>
                  <th>Account number</th>
                  <th>IFSC</th>
                  <th>SWIFT</th>
                  <th>Currency</th>
                  {canEdit ? <th aria-label="Actions" /> : null}
                </tr>
              </thead>
              <tbody>
                {accounts.map((account) => (
                  <tr key={account.id}>
                    <td data-l="Bank and branch" className="t1">
                      <b>{account.bankName}</b>
                    </td>
                    <td data-l="Name on the account">{account.accountName}</td>
                    <td data-l="Account number" className="num">
                      {account.accountNumber}
                    </td>
                    <td data-l="IFSC" className="num">
                      {account.ifsc ?? ""}
                    </td>
                    <td data-l="SWIFT" className="num">
                      {account.swift ?? ""}
                    </td>
                    <td data-l="Currency">{account.currency}</td>
                    {canEdit ? (
                      <td className="ac">
                        <button type="button" className="ib sm" aria-label={`Edit ${account.bankName}`} title="Edit" onClick={() => setEditing(account)}>
                          <Icon name="pencil" />
                        </button>
                        <button type="button" className="ib sm" aria-label={`Delete ${account.bankName}`} title="Delete" onClick={() => setDeleting(account)}>
                          <Icon name="trash-2" />
                        </button>
                      </td>
                    ) : null}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : (
          <div className="bd">
            <p className="muted">No bank account yet. Proformas print without bank details until one is added.</p>
          </div>
        )}
      </Panel>
      {editing ? (
        <BankForm
          account={editing === "new" ? null : editing}
          onClose={() => setEditing(null)}
          onSaved={(message) => {
            setEditing(null);
            toast(message);
          }}
        />
      ) : null}
      {deleting ? (
        <ConfirmBox
          title={`Delete ${deleting.bankName}?`}
          description="New proformas in this currency will no longer show it. Receipts already recorded keep its name."
          confirmLabel="Delete bank account"
          danger
          onClose={() => setDeleting(null)}
          onConfirm={async () => {
            const result = await deleteBankAccount(deleting.id);
            toast(result.ok ? result.message : result.error, !result.ok);
          }}
        />
      ) : null}
    </>
  );
}

function BankForm({ account, onClose, onSaved }: { account: BankAccount | null; onClose: () => void; onSaved: (message: string) => void }) {
  const form = useFormModel<BankValues>(
    {
      bankName: account?.bankName ?? "",
      accountName: account?.accountName ?? "",
      accountNumber: account?.accountNumber ?? "",
      ifsc: account?.ifsc ?? "",
      swift: account?.swift ?? "",
      currency: account?.currency ?? "INR",
    },
    check,
  );
  const rupees = form.values.currency === "INR";
  return (
    <FormOverlay
      form={form}
      title={account ? "Edit bank account" : "Add bank account"}
      submitLabel="Save"
      onClose={onClose}
      onSubmit={() => form.submit((values) => saveBankAccount(values, account?.id ?? null), onSaved)}
    >
      <Section>
        <SelectInput form={form} name="currency" label="Currency" required placeholder={null} options={CURRENCIES} hint="A proforma shows the account in its own currency" />
        <TextInput form={form} name="bankName" label="Bank and branch" required placeholder="Bank name, branch" />
        <TextInput form={form} name="accountName" label="Name on the account" required />
        <TextInput form={form} name="accountNumber" label="Account number" required />
        <TextInput form={form} name="ifsc" label="IFSC" required={rupees} optional={!rupees} upper />
        <TextInput form={form} name="swift" label="SWIFT code" required={!rupees} optional={rupees} upper />
      </Section>
    </FormOverlay>
  );
}
