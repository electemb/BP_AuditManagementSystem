"use client";

import { Section, TextInput, useFormModel } from "@/components/fields";
import { useToast } from "@/components/overlay";
import { Button, Note, Panel } from "@/components/ui";
import type { AllocationSettings } from "@/lib/scheduling-types";
import { saveAllocationSettings } from "../allocation/actions";

type Values = { rotationMonths: string; offerExpiryHours: string; checkInRadiusMetres: string };

const whole = (text: string, min: number, max: number) => /^\d+$/.test(text.trim()) && Number(text) >= min && Number(text) <= max;

function check(values: Values): Record<string, string> {
  const errors: Record<string, string> = {};
  if (!whole(values.rotationMonths, 0, 120)) errors.rotationMonths = "Enter a whole number of months from 0 to 120.";
  if (!whole(values.offerExpiryHours, 1, 720)) errors.offerExpiryHours = "Enter a whole number of hours from 1 to 720.";
  if (!whole(values.checkInRadiusMetres, 50, 50000)) errors.checkInRadiusMetres = "Enter a whole number of metres from 50 to 50,000.";
  return errors;
}

/** The rules allocation and visits work to: the rotation period, how long an offer stays open, and how far from the facility a check-in may be. */
export function AllocationSettingsPanel({ settings }: { settings: AllocationSettings }) {
  const toast = useToast();
  const form = useFormModel<Values>({ rotationMonths: String(settings.rotationMonths), offerExpiryHours: String(settings.offerExpiryHours), checkInRadiusMetres: String(settings.checkInRadiusMetres) },
    check,
  );
  const readOnly = !settings.canEdit;
  return (
    <form
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        void form.submit(saveAllocationSettings, (message) => toast(message));
      }}
    >
      <Panel
        title="Allocation and visits"
        description="Applied when auditors are checked for an audit, when a new offer is made, and when an auditor checks in."
        footer={
          settings.canEdit ? (
            <Button type="submit" kind="p" disabled={form.busy} aria-busy={form.busy}>
              Save allocation settings
            </Button>
          ) : undefined
        }
      >
        <div className="stack">
          {form.error ? <Note kind="bad">{form.error}</Note> : null}
          <Section>
            <TextInput form={form} name="rotationMonths" label="Rotation period (months)" required numeric readOnly={readOnly} hint="An auditor cannot return to the same client within this time" />
            <TextInput form={form} name="offerExpiryHours" label="Offers expire after (hours)" required numeric readOnly={readOnly} hint="The usual time an auditor has to reply" />
            <TextInput form={form} name="checkInRadiusMetres" label="Flag a check-in beyond (metres)" required numeric readOnly={readOnly} hint="Distance from the facility pin" />
          </Section>
        </div>
      </Panel>
    </form>
  );
}
