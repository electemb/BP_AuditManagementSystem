"use client";

import { useState } from "react";
import { Cell, Due } from "@/components/data";
import { FormOverlay, Lines, Section, SelectInput, TextInput, useFormModel, type LineColumn } from "@/components/fields";
import { Grid, type GridColumn } from "@/components/grid";
import { ConfirmBox, useToast } from "@/components/overlay";
import { Button, PageHead } from "@/components/ui";
import type { RateCard } from "@/lib/client-types";
import { moneyIn } from "@/lib/format";
import { copyRateCard, deleteRateCard, saveRateCard } from "./actions";
import { bandLabel, checkRate, rateValues, type BandRow, type RateValues } from "./rate-model";

type SchemeChoice = { value: string; label: string };

const COLUMNS: GridColumn<RateCard>[] = [
  { key: "scheme", label: "Scheme", value: (row) => `${row.schemeName} ${row.region}`, render: (row) => <Cell title={row.schemeName} sub={row.region} /> },
  { key: "dayRate", label: "Per man-day", right: true, value: (row) => row.dayRate, render: (row) => moneyIn(row.dayRate, row.currency) },
  { key: "reportFee", label: "Report fee", right: true, value: (row) => row.reportFee, render: (row) => moneyIn(row.reportFee, row.currency) },
  { key: "lodging", label: "Lodging", right: true, value: (row) => row.lodgingPerNight, render: (row) => moneyIn(row.lodgingPerNight, row.currency) },
  {
    key: "bands",
    label: "Man-days by size",
    noSort: true,
    value: (row) => row.bands.map((band) => band.manDays).join(", "),
    render: (row) => (
      <span className="row" style={{ flexWrap: "wrap", gap: 4 }}>
        {row.bands.map((band) => (
          <span key={band.workersUpTo} className="tag">
            {bandLabel(band.workersUpTo)}: {band.manDays}
          </span>
        ))}
      </span>
    ),
  },
  { key: "validTo", label: "Valid to", value: (row) => row.validTo, render: (row) => <Due date={row.validTo} /> },
  { key: "region", label: "Region", value: (row) => row.region, hidden: true },
];

/** The prices that fill a new quotation, one card per scheme and region (SRS FR-QT-02). */
export function RateCardsScreen({ cards, schemes, canEdit, today }: { cards: RateCard[]; schemes: SchemeChoice[]; canEdit: boolean; today: string }) {
  const toast = useToast();
  const [editing, setEditing] = useState<RateCard | "new" | null>(null);
  const [deleting, setDeleting] = useState<RateCard | null>(null);

  async function copy(card: RateCard) {
    const result = await copyRateCard(card.id);
    toast(result.ok ? result.message : result.error, !result.ok);
  }

  return (
    <>
      <PageHead
        title="Rate cards"
        description="Prices that fill a new quotation. Changing one does not alter quotations already sent."
        actions={
          canEdit ? (
            <Button kind="p" icon="plus" onClick={() => setEditing("new")}>
              Add rate card
            </Button>
          ) : null
        }
      />
      <Grid
        name="Rate cards"
        rows={cards}
        rowId={(row) => row.id}
        columns={COLUMNS}
        placeholder="Search scheme"
        filters={[{ key: "region", label: "Region" }]}
        onOpen={canEdit ? (row) => setEditing(row) : undefined}
        actions={
          canEdit
            ? (row) => [
                { label: "Edit", icon: "pencil", onSelect: () => setEditing(row) },
                { label: "Copy as new", icon: "copy-plus", onSelect: () => void copy(row) },
                { label: "Delete rate card", icon: "trash-2", danger: true, onSelect: () => setDeleting(row) },
              ]
            : undefined
        }
        empty={["badge-indian-rupee", "No rate cards yet", "Add one for each scheme and region so new quotations are priced for you."]}
      />
      {editing ? (
        <RateCardForm
          card={editing === "new" ? null : editing}
          schemes={schemes}
          today={today}
          onClose={() => setEditing(null)}
          onSaved={(message) => {
            setEditing(null);
            toast(message);
          }}
        />
      ) : null}
      {deleting ? (
        <ConfirmBox
          title="Delete this rate card?"
          description={`${deleting.schemeName}, ${deleting.region}. Quotations already made keep their prices. New quotations for this scheme and region will not be filled in.`}
          confirmLabel="Delete rate card"
          danger
          onClose={() => setDeleting(null)}
          onConfirm={async () => {
            const result = await deleteRateCard(deleting.id);
            toast(result.ok ? result.message : result.error, !result.ok);
          }}
        />
      ) : null}
    </>
  );
}

function RateCardForm({
  card,
  schemes,
  today,
  onClose,
  onSaved,
}: {
  card: RateCard | null;
  schemes: SchemeChoice[];
  today: string;
  onClose: () => void;
  onSaved: (message: string) => void;
}) {
  const form = useFormModel<RateValues>(rateValues(card), checkRate);
  const sign = form.values.region === "India" ? "\u20B9" : "$";
  const number = (key: keyof BandRow, placeholder: string): LineColumn<BandRow>["cell"] =>
    function BandCell(row, set, label, invalid) {
      return (
        <input
          className="in num"
          inputMode="numeric"
          aria-label={label}
          aria-invalid={invalid || undefined}
          autoComplete="off"
          placeholder={placeholder}
          value={row[key]}
          onChange={(event) => set({ [key]: event.target.value })}
        />
      );
    };
  const columns: LineColumn<BandRow>[] = [
    { key: "workersUpTo", label: "Workers, up to", required: true, cell: number("workersUpTo", "500") },
    { key: "manDays", label: "Man-days", required: true, cell: number("manDays", "2") },
  ];
  return (
    <FormOverlay
      form={form}
      title={card ? "Edit rate card" : "Add rate card"}
      submitLabel={card ? "Save changes" : "Add rate card"}
      onClose={onClose}
      onSubmit={() => form.submit((values) => saveRateCard(values, card?.id ?? null), onSaved)}
    >
      <Section>
        <SelectInput form={form} name="schemeCode" label="Scheme" required options={schemes} />
        <SelectInput form={form} name="region" label="Region" required placeholder={null} options={["India", "International"]} hint={`Priced in ${sign === "$" ? "US dollars" : "rupees"}`} />
        <TextInput form={form} name="dayRate" label="Rate per man-day" required numeric prefix={sign} />
        <TextInput form={form} name="reportFee" label="Report fee" required numeric prefix={sign} />
        <TextInput form={form} name="lodgingPerNight" label="Lodging per night" required numeric prefix={sign} />
        <TextInput form={form} name="portalFee" label="Portal fee" optional numeric prefix={sign} />
        <TextInput form={form} name="validFrom" type="date" label="Valid from" required />
        <TextInput form={form} name="validTo" type="date" label="Valid to" required min={form.values.validFrom || today} />
      </Section>
      <Section title="Man-days by factory size" description="Use 99999 workers for the band that covers every larger factory.">
        <Lines<RateValues, BandRow> form={form} name="bands" columns={columns} addLabel="Add size band" blank={() => ({ workersUpTo: "", manDays: "" })} />
      </Section>
    </FormOverlay>
  );
}
