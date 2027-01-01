"use client";

import { useRouter } from "next/navigation";
import { Check, FormOverlay, MultiSelect, Section, SelectInput, TextArea, TextInput, narrowForm, useFormModel, type FormModel } from "@/components/fields";
import { ConfirmBox, useToast } from "@/components/overlay";
import { Button, Icon, Note } from "@/components/ui";
import type { ClientOptions, Facility, Scheme } from "@/lib/client-types";
import { deleteFacility, saveFacility } from "./actions";
import { blankFacility, checkFacility, type FacilityFields, type FacilityInput } from "./facility-model";

export type FacilityDialog =
  | { kind: "add"; companyId?: string }
  | { kind: "edit"; facility: Facility }
  | { kind: "delete"; facility: Facility };

export function FacilityDialogs({
  dialog,
  options,
  onClose,
  afterDelete,
}: {
  dialog: FacilityDialog | null;
  options: ClientOptions;
  onClose: () => void;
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
      return <FacilityForm companyId={dialog.companyId} options={options} onClose={onClose} onSaved={saved} />;
    case "edit":
      return <FacilityForm facility={dialog.facility} options={options} onClose={onClose} onSaved={saved} />;
    case "delete":
      return (
        <ConfirmBox
          title={`Delete ${dialog.facility.name}?`}
          description="The facility, its portal IDs and its dates to avoid will be removed. This cannot be undone."
          confirmLabel="Delete facility"
          danger
          onClose={onClose}
          onConfirm={async () => {
            const result = await deleteFacility(dialog.facility.id);
            toast(result.ok ? result.message : result.error, !result.ok);
            if (result.ok && afterDelete) router.push(afterDelete);
          }}
        />
      );
    default:
      return null;
  }
}

function FacilityForm({
  facility,
  companyId,
  options,
  onClose,
  onSaved,
}: {
  facility?: Facility;
  /** Set when the form is opened from a company, which is then not asked for. */
  companyId?: string;
  options: ClientOptions;
  onClose: () => void;
  onSaved: (message: string) => void;
}) {
  const schemes = options.schemes.filter((scheme) => scheme.isLive || facility?.portalIds.some((id) => id.schemeCode === scheme.code));
  const form = useFormModel<FacilityInput>({ companyId: facility?.companyId ?? companyId ?? "", ...blankFacility(schemes, facility) }, checkFacility);

  return (
    <FormOverlay
      drawer
      form={form}
      title={facility ? "Edit facility" : "Add facility"}
      description={facility ? facility.name : "A factory we audit, with its location pin."}
      submitLabel={facility ? "Save changes" : "Add facility"}
      onClose={onClose}
      onSubmit={() => form.submit((input) => saveFacility(facility?.id ?? null, input), onSaved)}
    >
      {facility || companyId ? null : (
        <Section>
          <SelectInput
            form={form}
            name="companyId"
            label="Company"
            span={12}
            required
            options={options.companies.filter((company) => company.relationship !== "Brand").map((company) => ({ value: company.id, label: company.name }))}
          />
        </Section>
      )}
      <FacilitySections form={narrowForm<FacilityFields, FacilityInput>(form)} options={options} schemes={schemes} />
      {form.errors.companyId && (facility || companyId) ? <Note kind="bad">{form.errors.companyId.join(" ")}</Note> : null}
    </FormOverlay>
  );
}

export type FacilityPart = "location" | "portalIds" | "blackouts";
const ALL_PARTS: FacilityPart[] = ["location", "portalIds", "blackouts"];

/** The facility's own fields, for any form that holds them: what it makes, where it is, its portal IDs and the dates to avoid. */
export function FacilitySections({
  form,
  options,
  schemes,
  parts = ALL_PARTS,
}: {
  form: FormModel<FacilityFields>;
  options: Pick<ClientOptions, "facilityTypes" | "processes">;
  /** The schemes whose portal IDs are asked for. */
  schemes: Scheme[];
  parts?: FacilityPart[];
}) {
  const { values } = form;
  const toast = useToast();

  function locate() {
    if (!navigator.geolocation) {
      toast("This browser cannot share its location.", true);
      return;
    }
    navigator.geolocation.getCurrentPosition(
      (position) => form.patch({ latitude: position.coords.latitude.toFixed(5), longitude: position.coords.longitude.toFixed(5) }),
      () => toast("The location could not be read. Enter the pin by hand.", true),
    );
  }

  const setRow = (index: number, change: Partial<FacilityFields["blackouts"][number]>) =>
    form.set("blackouts", values.blackouts.map((row, i) => (i === index ? { ...row, ...change } : row)));
  const hasPin = values.latitude.trim() !== "" && values.longitude.trim() !== "";

  return (
    <>
      <Section title="Facility">
        <TextInput form={form} name="name" label="Facility name" required />
        <SelectInput form={form} name="type" label="Facility type" required options={options.facilityTypes} />
        <TextInput form={form} name="products" label="Products" required />
        <TextInput form={form} name="workers" label="Number of workers" numeric required hint="Sets the man-days on the quotation" />
        <MultiSelect form={form} name="processes" label="Production processes" required options={options.processes} />
        <Check form={form} name="wastewaterTreatedOnSite" label="Wastewater is treated on site" switchLook />
      </Section>
      {parts.includes("location") ? (
      <Section title="Location">
        <TextArea form={form} name="address" label="Address" rows={2} required />
        <TextInput form={form} name="city" label="City" required />
        <TextInput form={form} name="postalCode" label="PIN or postal code" required />
        <TextInput form={form} name="latitude" label="Latitude" numeric required placeholder="11.0168" />
        <TextInput form={form} name="longitude" label="Longitude" numeric required placeholder="76.9558" />
        <div className="f s12">
          <div className="row wrap">
            <Button small icon="locate-fixed" onClick={locate}>
              Use my current location
            </Button>
            {hasPin ? (
              <a className="b sm" target="_blank" rel="noopener" href={`https://www.google.com/maps?q=${encodeURIComponent(`${values.latitude},${values.longitude}`)}`}>
                <Icon name="map" />
                <span>Check on a map</span>
              </a>
            ) : null}
          </div>
          <div className="hint">Check-in distance is measured from this pin.</div>
        </div>
      </Section>
      ) : null}
      {parts.includes("portalIds") && schemes.length ? (
      <Section title="Portal IDs" description="One ID per facility on each portal. A repeated ID is not accepted.">
        {schemes.map((scheme) => {
          const key = `portalIds.${scheme.code}`;
          const errors = form.errors[key];
          return (
            <div key={scheme.code} className={`f ${errors ? "e" : ""}`}>
              <label htmlFor={`pid-${scheme.code}`}>
                {scheme.facilityIdLabel} <span className="muted">(optional)</span>
              </label>
              <input
                id={`pid-${scheme.code}`}
                className="in"
                autoComplete="off"
                value={values.portalIds[scheme.code] ?? ""}
                aria-invalid={errors ? true : undefined}
                onChange={(event) => form.set("portalIds", { ...values.portalIds, [scheme.code]: event.target.value })}
              />
              {errors ? (
                <div className="er">
                  <Icon name="circle-alert" />
                  {errors.join(" ")}
                </div>
              ) : null}
            </div>
          );
        })}
      </Section>
      ) : null}
      {parts.includes("blackouts") ? (
      <Section title="Dates to avoid" description="Holidays and shutdowns, used for announced and semi-announced audits.">
        <div className={`f s12 ${form.errors.blackouts ? "e" : ""}`}>
          {values.blackouts.length ? (
            <table className="lines rs">
              <thead>
                <tr>
                  <th style={{ width: "25%" }}>
                    Start <span className="rq">*</span>
                  </th>
                  <th style={{ width: "25%" }}>
                    End <span className="rq">*</span>
                  </th>
                  <th>Reason</th>
                  <th style={{ width: 40 }}>
                    <span className="sr">Remove</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {values.blackouts.map((row, index) => (
                  <tr key={index}>
                    <td>
                      <input className="in num" type="date" aria-label={`Start of row ${index + 1}`} value={row.startsOn} onChange={(event) => setRow(index, { startsOn: event.target.value })} />
                    </td>
                    <td>
                      <input className="in num" type="date" aria-label={`End of row ${index + 1}`} value={row.endsOn} min={row.startsOn} onChange={(event) => setRow(index, { endsOn: event.target.value })} />
                    </td>
                    <td>
                      <input className="in" aria-label={`Reason for row ${index + 1}`} value={row.reason} onChange={(event) => setRow(index, { reason: event.target.value })} />
                    </td>
                    <td>
                      <button
                        type="button"
                        className="ib"
                        aria-label={`Remove row ${index + 1}`}
                        title={`Remove row ${index + 1}`}
                        onClick={() => form.set("blackouts", values.blackouts.filter((_, i) => i !== index))}
                      >
                        <Icon name="trash-2" />
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          ) : (
            <p className="muted" style={{ padding: "4px 0 10px" }}>
              No dates to avoid.
            </p>
          )}
          {form.errors.blackouts ? (
            <div className="er">
              <Icon name="circle-alert" />
              {form.errors.blackouts.join(" ")}
            </div>
          ) : null}
          <div>
            <Button small icon="plus" onClick={() => form.set("blackouts", [...values.blackouts, { startsOn: "", endsOn: "", reason: "" }])}>
              Add dates
            </Button>
          </div>
        </div>
      </Section>
      ) : null}
    </>
  );
}
