"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Check, FormOverlay, RadioCards, Section, SelectInput, TextArea, useFormModel } from "@/components/fields";
import { useToast } from "@/components/overlay";
import { Button, DescriptionList, Empty, LinkButton, Note, PageHead, Panel, Pill } from "@/components/ui";
import { formatDate, moneyIn } from "@/lib/format";
import type { MyOffer, MyWork } from "@/lib/scheduling-types";
import { COMMUNICATION_LABELS } from "../allocation/allocation-model";
import { acceptOffer, declineOffer, type AcceptValues, type DeclineValues } from "./actions";

/** Reasons that mean nothing without a few words more. */
const NEEDS_DETAILS = ["Conflict of interest", "Other"];

const place = (offer: MyOffer) => `${offer.facilityName}, ${offer.companyName}`;

function AcceptForm({ offer, onClose, onSaved }: { offer: MyOffer; onClose: () => void; onSaved: (message: string, accepted: boolean) => void }) {
  const form = useFormModel<AcceptValues>({ conflict: "", details: "", agreed: false }, (values) => {
    const errors: Record<string, string> = {};
    if (!values.conflict) errors.conflict = "Tell us whether you have a conflict.";
    if (values.conflict === "yes" && !values.details.trim()) errors.details = "Describe the conflict.";
    if (values.conflict === "no" && !values.agreed) errors.agreed = "Confirm to accept.";
    return errors;
  });
  const { conflict } = form.values;
  return (
    <FormOverlay
      form={form}
      title="Accept this offer"
      description={place(offer)}
      submitLabel={conflict === "yes" ? "Declare conflict" : "Accept offer"}
      onClose={onClose}
      onSubmit={() => form.submit((values) => acceptOffer(offer.id, values), onSaved)}
    >
      <Section>
        <RadioCards
          form={form}
          name="conflict"
          label="Conflict of interest"
          required
          options={[
            { value: "no", label: "No conflict", sub: "I have no tie to the facility, its company or the paying party" },
            { value: "yes", label: "I have a conflict", sub: "The offer goes back to Operations" },
          ]}
        />
        {conflict === "yes" ? <TextArea form={form} name="details" label="Describe the conflict" required rows={3} /> : null}
        {conflict === "no" ? (
          <Check
            form={form}
            name="agreed"
            required
            label={`I accept the dates, man-days${offer.fee ? ` and the fee of ${moneyIn(offer.fee, offer.currency)}` : ""}`}
          />
        ) : null}
      </Section>
    </FormOverlay>
  );
}

function DeclineForm({ offer, reasons, onClose, onSaved }: { offer: MyOffer; reasons: string[]; onClose: () => void; onSaved: (message: string) => void }) {
  const form = useFormModel<DeclineValues>({ reason: "", details: "" }, (values) => {
    const errors: Record<string, string> = {};
    if (!values.reason) errors.reason = "Choose the reason.";
    if (NEEDS_DETAILS.includes(values.reason) && !values.details.trim()) errors.details = "Enter the details.";
    return errors;
  });
  const needsDetails = NEEDS_DETAILS.includes(form.values.reason);
  return (
    <FormOverlay
      form={form}
      title="Decline this offer"
      description={place(offer)}
      submitLabel="Decline offer"
      onClose={onClose}
      onSubmit={() => form.submit((values) => declineOffer(offer.id, values), onSaved)}
    >
      <Section>
        <SelectInput form={form} name="reason" label="Reason" required span={12} options={reasons} />
        <TextArea form={form} name="details" label="Details" required={needsDetails} optional={!needsDetails} rows={3} />
      </Section>
    </FormOverlay>
  );
}

/** What the auditor has been offered: the ones waiting for an answer as cards, the rest as a list. */
export function MyOffersScreen({ work }: { work: MyWork }) {
  const router = useRouter();
  const toast = useToast();
  const [dialog, setDialog] = useState<{ kind: "accept" | "decline"; offer: MyOffer } | null>(null);
  const waiting = work.offers.filter((offer) => offer.status === "Offered");
  const earlier = work.offers.filter((offer) => offer.status !== "Offered");
  const close = () => setDialog(null);

  return (
    <>
      <PageHead title="Offers" description={waiting.length ? "Reply before the offer expires." : "Audits offered to you appear here."} />
      <div className="stack">
        {work.conductAccepted ? null : (
          <Note kind="warn">
            Accept the code of conduct to get new offers. <Link href="/code-of-conduct">Read and accept</Link>
          </Note>
        )}
        {waiting.length ? (
          waiting.map((offer) => {
            const announced = offer.communication === "Announced";
            return (
              <section key={offer.id} className="pn">
                <div className="oc">
                  <div className="row top">
                    <div className="cell sp">
                      <b style={{ fontSize: 18 }}>{offer.facilityName}</b>
                      <small>{[offer.companyName, offer.city].filter(Boolean).join(", ")}</small>
                    </div>
                    <Pill>{COMMUNICATION_LABELS[offer.communication]}</Pill>
                  </div>
                  <DescriptionList
                    items={[
                      ["Scheme", offer.schemeName],
                      ["Man-days", offer.manDays],
                      announced
                        ? ["Date", offer.firstDay === offer.lastDay ? formatDate(offer.firstDay) : `${formatDate(offer.firstDay)} to ${formatDate(offer.lastDay)}`]
                        : ["Date range", `${formatDate(offer.windowFrom)} to ${formatDate(offer.windowTo)}`],
                      ...(offer.fee === null ? [] : ([["Fee", <b key="fee">{moneyIn(offer.fee, offer.currency)}</b>]] as [string, React.ReactNode][])),
                      ...(offer.distanceKm === null ? [] : ([["Distance", `${offer.distanceKm.toLocaleString("en-IN")} km from ${work.baseCity}`]] as [string, React.ReactNode][])),
                      ["Reply by", formatDate(offer.expiresAt)],
                    ]}
                  />
                  {offer.note ? <p className="soft">{offer.note}</p> : null}
                  {announced ? null : <Note icon="lock">You see the exact date after you accept.</Note>}
                  <div className="row">
                    <Button style={{ flex: 1 }} onClick={() => setDialog({ kind: "decline", offer })}>
                      Decline
                    </Button>
                    <Button kind="p" style={{ flex: 2 }} onClick={() => setDialog({ kind: "accept", offer })}>
                      Accept offer
                    </Button>
                  </div>
                </div>
              </section>
            );
          })
        ) : (
          <div className="pn">
            <Empty icon="inbox" title="No offers waiting" description="Keep your available dates up to date so Operations can find you.">
              <LinkButton href="/availability">Update my dates</LinkButton>
            </Empty>
          </div>
        )}
        {earlier.length ? (
          <Panel title="Earlier offers" raw>
            <div className="li">
              {earlier.map((offer) => (
                <div key={offer.id}>
                  <span className="cell sp">
                    <b>{offer.facilityName}</b>
                    <small>
                      {formatDate(offer.sentOn)}
                      {offer.reason ? `. ${offer.reason}` : ""}
                    </small>
                  </span>
                  <Pill>{offer.status}</Pill>
                </div>
              ))}
            </div>
          </Panel>
        ) : null}
      </div>

      {dialog?.kind === "accept" ? (
        <AcceptForm
          offer={dialog.offer}
          onClose={close}
          onSaved={(message, accepted) => {
            close();
            toast(message);
            if (accepted) router.push("/booked");
          }}
        />
      ) : null}
      {dialog?.kind === "decline" ? (
        <DeclineForm
          offer={dialog.offer}
          reasons={work.declineReasons}
          onClose={close}
          onSaved={(message) => {
            close();
            toast(message);
          }}
        />
      ) : null}
    </>
  );
}
