"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { TAX_SENTENCE, Totals } from "@/components/documents";
import { Lines, Section, SelectInput, TextArea, TextInput, useFormModel, type LineColumn } from "@/components/fields";
import { ConfirmBox, useToast } from "@/components/overlay";
import { Button, Note, PageHead, Panel } from "@/components/ui";
import type { QuotableEnrollment, Quotation, QuotationOptions } from "@/lib/client-types";
import { addDays, moneyIn } from "@/lib/format";
import { saveQuotation } from "./actions";
import { amountsOf, blankQuotation, checkQuotation, rowAmount, toRows, valuesOf, type FeeRow, type QuotationValues } from "./quotation-model";

/** What the form needs to know about the enrollment being quoted. An existing quotation supplies its own. */
type Subject = Pick<QuotableEnrollment, "currency" | "conditions" | "tax" | "hasRateCard">;

/**
 * The quotation form: a new quotation, a draft being edited, or the next revision of one
 * the client has seen (SRS FR-QT-01 to 03).
 */
export function QuotationForm({
  options,
  quotation,
  revision = false,
  enrollmentId,
}: {
  options: QuotationOptions;
  quotation?: Quotation;
  revision?: boolean;
  /** The enrollment to start from, when the form is opened from one. */
  enrollmentId?: string;
}) {
  const router = useRouter();
  const toast = useToast();
  const [leaving, setLeaving] = useState(false);
  const { today, discountLimitPercent: limit, maxDiscountPercent } = options;
  const validUntil = addDays(today, options.defaultValidDays);
  const preset = options.enrollments.find((enrollment) => enrollment.enrollmentId === enrollmentId);
  const [initial] = useState<QuotationValues>(() => (quotation ? valuesOf(quotation, revision, today, validUntil) : blankQuotation(preset, today, validUntil)));
  const form = useFormModel<QuotationValues>(initial, (values) => checkQuotation(values, revision, maxDiscountPercent));
  const { values } = form;

  const chosen = options.enrollments.find((enrollment) => enrollment.enrollmentId === values.enrollmentId);
  const subject: Subject | undefined = quotation
    ? { currency: quotation.summary.currency, conditions: quotation.conditions, tax: quotation.amounts.tax, hasRateCard: true }
    : chosen;
  const currency = subject?.currency ?? "INR";
  const discount = Number(values.discountPercent) || 0;
  const nextRevision = (quotation?.summary.revision ?? 0) + 1;
  const back = quotation ? `/quotations/${quotation.summary.id}` : "/quotations";
  const title = !quotation ? "New quotation" : revision ? `New revision of ${quotation.summary.number}` : `Edit ${quotation.summary.number}`;

  const columns: LineColumn<FeeRow>[] = [
    {
      key: "item",
      label: "Item",
      required: true,
      width: "42%",
      cell: (row, set, label, invalid) => (
        <input className="in" aria-label={label} aria-invalid={invalid || undefined} autoComplete="off" value={row.item} onChange={(event) => set({ item: event.target.value })} />
      ),
    },
    {
      key: "quantity",
      label: "Quantity",
      required: true,
      cell: (row, set, label, invalid) => (
        <input
          className="in num"
          inputMode="decimal"
          aria-label={label}
          aria-invalid={invalid || undefined}
          autoComplete="off"
          value={row.quantity}
          onChange={(event) => set({ quantity: event.target.value })}
        />
      ),
    },
    {
      key: "rate",
      label: "Rate",
      required: true,
      cell: (row, set, label, invalid) => (
        <input
          className="in num"
          inputMode="decimal"
          aria-label={label}
          aria-invalid={invalid || undefined}
          autoComplete="off"
          value={row.rate}
          onChange={(event) => set({ rate: event.target.value })}
        />
      ),
    },
    { key: "amount", label: "Amount", cell: (row) => <span className="num nw">{moneyIn(rowAmount(row), currency)}</span> },
  ];

  function pick(id: string) {
    const enrollment = options.enrollments.find((candidate) => candidate.enrollmentId === id);
    form.patch({ enrollmentId: id, lines: enrollment ? toRows(enrollment.fees) : [] });
  }

  const submit = () =>
    form.submit(
      (current) => saveQuotation(current, quotation?.summary.id ?? null, revision),
      (message, id) => {
        toast(message);
        router.push(`/quotations/${id}`);
      },
    );
  const changed = JSON.stringify(values) !== JSON.stringify(initial);
  const loose = Object.entries(form.errors).filter(([key]) => /[[\]]/.test(key));

  return (
    <>
      <PageHead title={title} crumbs={quotation ? [["Quotations", "/quotations"], [quotation.summary.number, back]] : [["Quotations", "/quotations"]]} />
      <div className="fl">
        <form
          className="pn"
          noValidate
          onSubmit={(event) => {
            event.preventDefault();
            void submit();
          }}
        >
          <div className="bd">
            {form.error || loose.length ? (
              <div style={{ marginBottom: 16 }}>
                <Note kind="bad">{form.error ?? loose.map(([, messages]) => messages.join(" ")).join(" ")}</Note>
              </div>
            ) : null}
            <Section title="Client">
              {quotation ? (
                <div className="f s12">
                  <label htmlFor="quoted-enrollment">Approved enrollment</label>
                  <input
                    id="quoted-enrollment"
                    className="in"
                    readOnly
                    value={`${quotation.enrollmentNumber}, ${quotation.summary.companyName}, ${quotation.summary.facilityName}`}
                  />
                </div>
              ) : (
                <SelectInput
                  form={form}
                  name="enrollmentId"
                  label="Approved enrollment"
                  required
                  span={12}
                  hint="Only enrollments with a Go decision are listed"
                  onPick={pick}
                  options={options.enrollments.map((enrollment) => ({
                    value: enrollment.enrollmentId,
                    label: `${enrollment.number}, ${enrollment.companyName}, ${enrollment.facilityName}, ${enrollment.schemeName}`,
                  }))}
                />
              )}
              {subject?.conditions ? (
                <div className="f s12">
                  <Note kind="warn">
                    <b>Conditions from research:</b> {subject.conditions}
                  </Note>
                </div>
              ) : null}
              <TextInput form={form} name="quotedOn" type="date" label="Quotation date" required />
              <TextInput form={form} name="validUntil" type="date" label="Valid until" required min={values.quotedOn || undefined} />
            </Section>
            <Section title="Fees" description="Filled from the rate card. Change a line if this client needs something different.">
              {subject && !subject.hasRateCard ? (
                <div className="f s12">
                  <Note kind="warn">No rate card covers this scheme and region today. Add the fees yourself, or ask an Admin to add a rate card.</Note>
                </div>
              ) : null}
              {subject ? (
                <Lines<QuotationValues, FeeRow>
                  form={form}
                  name="lines"
                  columns={columns}
                  addLabel="Add fee"
                  none="No fees yet. Add the first one."
                  blank={() => ({ item: "", quantity: "1", rate: "" })}
                />
              ) : (
                <div className={`f s12 ${form.errors.lines ? "e" : ""}`}>
                  <p className="muted">Select an enrollment to fill the fees.</p>
                </div>
              )}
            </Section>
            <Section title="Discount">
              <TextInput form={form} name="discountPercent" label="Discount" numeric prefix="%" hint={`Above ${limit}% needs Admin approval`} />
              {discount > 0 ? <TextInput form={form} name="discountReason" label="Reason for discount" required /> : null}
              {discount > limit ? (
                <div className="f s12">
                  <Note kind="warn">This is above the {limit}% limit. It goes to an Admin before it can be sent.</Note>
                </div>
              ) : null}
              <TextArea form={form} name="note" label={revision ? "What changed in this revision" : "Note for the client"} required={revision} optional={!revision} />
            </Section>
          </div>
          <div className="fbar">
            <Button onClick={() => (changed ? setLeaving(true) : router.push(back))}>Cancel</Button>
            <span className="sp" />
            <Button type="submit" kind="p" disabled={form.busy} aria-busy={form.busy}>
              {revision ? `Save revision ${nextRevision}` : "Save quotation"}
            </Button>
          </div>
        </form>
        <aside>
          <Panel title="Summary">
            {subject ? (
              <>
                <Totals amounts={amountsOf(values.lines, values.discountPercent, subject.tax)} discountPercent={discount} currency={currency} />
                <p className="muted small" style={{ marginTop: 12 }}>
                  {TAX_SENTENCE[subject.tax.treatment]}
                </p>
              </>
            ) : (
              <p className="muted">Totals appear once you select an enrollment.</p>
            )}
          </Panel>
          {quotation ? (
            <div style={{ marginTop: 16 }}>
              <Panel title="Current revision">
                <div className="row">
                  <span className="sp">Revision {quotation.summary.revision}</span>
                  <b className="num">{moneyIn(quotation.amounts.total, quotation.summary.currency)}</b>
                </div>
              </Panel>
            </div>
          ) : null}
        </aside>
      </div>
      {leaving ? (
        <ConfirmBox
          title="Leave without saving?"
          description="What you entered on this page will be lost."
          confirmLabel="Leave page"
          danger
          onClose={() => setLeaving(false)}
          onConfirm={() => router.push(back)}
        />
      ) : null}
    </>
  );
}
