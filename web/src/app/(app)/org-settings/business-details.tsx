"use client";

import { Section, SelectInput, TextArea, TextInput, useFormModel } from "@/components/fields";
import { useToast } from "@/components/overlay";
import { Button, Note, Panel } from "@/components/ui";
import type { BusinessProfile } from "@/lib/client-types";
import { formatDateTime } from "@/lib/format";
import { saveBusinessProfile } from "../rate-cards/actions";
import { checkProfile, profileValues, type ProfileValues } from "../rate-cards/rate-model";

/** The organisation's own details and commercial rules, printed on and applied to quotations and agreements. */
export function BusinessDetails({ profile, canEdit }: { profile: BusinessProfile; canEdit: boolean }) {
  const toast = useToast();
  const form = useFormModel<ProfileValues>(profileValues(profile), checkProfile);
  const readOnly = !canEdit;
  return (
    <form
      noValidate
      className="stack"
      onSubmit={(event) => {
        event.preventDefault();
        void form.submit(saveBusinessProfile, (message) => toast(message));
      }}
    >
      {form.error ? <Note kind="bad">{form.error}</Note> : null}
      {profile.updatedAt ? null : <Note kind="warn">These details have not been saved yet. Quotations and agreements print them, so fill them in before the first quotation goes out.</Note>}
      <Panel
        title="Business details"
        description={profile.updatedAt ? `Printed on quotations and agreements. Last changed ${formatDateTime(profile.updatedAt)}` : "Printed on quotations and agreements."}
      >
        <Section>
          <TextInput form={form} name="tradingName" label="Trading name" required readOnly={readOnly} />
          <TextInput form={form} name="legalName" label="Legal name" required readOnly={readOnly} />
          <TextInput form={form} name="gstin" label="GSTIN" required upper readOnly={readOnly} />
          <TextInput form={form} name="pan" label="PAN" required upper readOnly={readOnly} />
          <SelectInput form={form} name="state" label="State" required options={profile.states} disabled={readOnly} hint="Clients in this state pay CGST and SGST. Others in India pay IGST." />
          <TextInput form={form} name="phone" type="tel" label="Phone" required readOnly={readOnly} />
          <TextInput form={form} name="email" type="email" label="Billing email" required readOnly={readOnly} />
          <TextArea form={form} name="address" label="Address" required />
        </Section>
      </Panel>
      <Panel title="Commercial and tax" description="Applied to new quotations. Quotations already made keep their figures.">
        <Section>
          <TextInput form={form} name="advancePercent" label="Default advance" required numeric prefix="%" readOnly={readOnly} />
          <TextInput
            form={form}
            name="discountLimitPercent"
            label="Discount limit without approval"
            required
            numeric
            prefix="%"
            readOnly={readOnly}
            hint="A larger discount needs an Admin before the quotation can be sent"
          />
          <TextInput form={form} name="gstRatePercent" label="GST rate" required numeric prefix="%" readOnly={readOnly} />
          <TextInput form={form} name="sacCode" label="SAC code" required readOnly={readOnly} />
          <TextInput form={form} name="lutNumber" label="LUT number" required readOnly={readOnly} hint="For exports billed in US dollars without tax" />
        </Section>
      </Panel>
      {canEdit ? (
        <div className="row">
          <span className="sp" />
          <Button type="submit" kind="p" disabled={form.busy} aria-busy={form.busy}>
            Save business details
          </Button>
        </div>
      ) : null}
    </form>
  );
}
