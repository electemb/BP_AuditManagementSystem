"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Timeline } from "@/components/data";
import { QuotationDocument } from "@/components/documents";
import { FileInput, FormOverlay, MultiSelect, RadioCards, Section, SelectInput, TextArea, TextInput, useFormModel } from "@/components/fields";
import { ConfirmBox, useToast } from "@/components/overlay";
import { Button, DescriptionList, LinkButton, Note, PageHead, Panel, Pill } from "@/components/ui";
import type { Quotation } from "@/lib/client-types";
import { formatDate, moneyIn } from "@/lib/format";
import { ClientLinkBox } from "../../agreements/link-box";
import { acceptQuotation, approveDiscount, deleteQuotation, rejectQuotation, sendQuotation } from "../actions";
import {
  AGREEMENT_LABELS,
  SIGNED_FILE_HELP,
  acceptFormData,
  checkAccept,
  checkSend,
  contactLabels,
  type AcceptValues,
  type SendValues,
} from "../quotation-model";

type Dialog = "send" | "approve" | "reject" | "delete" | "accept";

/** One quotation: the printable document, its revisions and what can be done with it next (SRS FR-QT-01 to 06). */
export function QuotationScreen({ quotation, today, openSend }: { quotation: Quotation; today: string; openSend: boolean }) {
  const router = useRouter();
  const toast = useToast();
  const { summary, can } = quotation;
  const needsApproval = quotation.discountApproval === "Needed";
  const [dialog, setDialog] = useState<Dialog | null>(openSend && can.send && !needsApproval ? "send" : null);
  const [link, setLink] = useState<{ id: string; number: string; token: string } | null>(null);
  const close = () => setDialog(null);
  const saved = (message: string) => {
    close();
    toast(message);
  };
  const send = () => (needsApproval ? toast("An Admin must approve the discount first.", true) : setDialog("send"));

  return (
    <>
      <PageHead
        title={summary.number}
        crumbs={[["Quotations", "/quotations"]]}
        description={
          <>
            <Link href={`/companies/${summary.companyId}`}>{quotation.companyLegalName}</Link> <Pill>{summary.status}</Pill>
          </>
        }
        actions={
          <>
            <Button icon="printer" onClick={() => window.print()}>
              Print or save as PDF
            </Button>
            {can.approveDiscount ? (
              <Button kind="p" onClick={() => setDialog("approve")}>
                Approve discount
              </Button>
            ) : null}
            {can.edit ? (
              <LinkButton icon="pencil" href={`/quotations/${summary.id}/edit`}>
                Edit
              </LinkButton>
            ) : null}
            {can.delete ? (
              <Button kind="d" icon="trash-2" onClick={() => setDialog("delete")}>
                Delete
              </Button>
            ) : null}
            {can.send ? (
              <Button kind="p" icon="send" onClick={send}>
                Send to client
              </Button>
            ) : null}
            {can.reject ? <Button onClick={() => setDialog("reject")}>Mark rejected</Button> : null}
            {can.revise ? (
              <LinkButton icon="copy-plus" href={`/quotations/${summary.id}/edit?revision=1`}>
                New revision
              </LinkButton>
            ) : null}
            {quotation.agreement ? (
              <LinkButton kind={summary.status === "Accepted" ? "" : "p"} icon="file-signature" href={`/agreements/${quotation.agreement.id}`}>
                Open agreement
              </LinkButton>
            ) : can.accept ? (
              <Button kind="p" onClick={() => setDialog("accept")}>
                Client accepted
              </Button>
            ) : null}
          </>
        }
      />
      <div className="stack">
        {needsApproval ? (
          <Note kind="warn">
            A discount of {summary.discountPercent}% is above the {quotation.discountLimitPercent}% limit and is waiting for an Admin. Reason given:{" "}
            {quotation.discountReason}
          </Note>
        ) : null}
        {summary.status === "Expired" ? (
          <Note kind="warn">This quotation lapsed on {formatDate(summary.validUntil)}. Create a new revision with a later date to continue.</Note>
        ) : null}
        {quotation.conditions && summary.status !== "Accepted" && summary.status !== "Rejected" ? (
          <Note kind="warn">
            <b>Conditions from research:</b> {quotation.conditions}
          </Note>
        ) : null}
        <div className="fl">
          <QuotationDocument
            number={summary.number}
            revision={summary.revision}
            quotedOn={summary.quotedOn}
            validUntil={summary.validUntil}
            parties={quotation.document}
            lines={quotation.lines}
            amounts={quotation.amounts}
            discountPercent={summary.discountPercent}
            currency={summary.currency}
            advancePercent={quotation.advancePercent}
          />
          <aside className="stack">
            <Panel title="Revisions">
              <Timeline
                items={quotation.revisions.map((revision) => ({
                  id: String(revision.revision),
                  title: `Revision ${revision.revision}, ${moneyIn(revision.netAmount, summary.currency)} before tax`,
                  text: revision.note ?? undefined,
                  meta: `${revision.madeBy ? `${revision.madeBy}, ` : ""}${formatDate(revision.madeAt)}`,
                  icon: "file-text",
                }))}
              />
            </Panel>
            <Panel title="Linked records">
              <DescriptionList
                one
                items={[
                  ["Enrollment", <Link key="enrollment" href={`/enrollments/${summary.enrollmentId}`}>{quotation.enrollmentNumber}</Link>],
                  [
                    "Agreement",
                    quotation.agreement ? (
                      <span key="agreement">
                        <Link href={`/agreements/${quotation.agreement.id}`}>{quotation.agreement.number}</Link>{" "}
                        <Pill>{AGREEMENT_LABELS[quotation.agreement.status]}</Pill>
                      </span>
                    ) : (
                      "Not created"
                    ),
                  ],
                  ["Audit", "Not created"],
                  ["Owner", summary.ownerName],
                  ...(quotation.sentAt
                    ? ([["Sent", `${formatDate(quotation.sentAt)} by ${quotation.sentChannel} to ${quotation.sentTo}`]] as [string, string][])
                    : []),
                  ...(quotation.discountReason ? ([["Discount reason", quotation.discountReason]] as [string, string][]) : []),
                  ...(quotation.rejectedReason ? ([["Rejected because", quotation.rejectedReason]] as [string, string][]) : []),
                ]}
              />
            </Panel>
          </aside>
        </div>
      </div>
      {dialog === "send" ? <SendForm quotation={quotation} onClose={close} onSaved={saved} /> : null}
      {dialog === "accept" ? (
        <AcceptForm
          quotation={quotation}
          today={today}
          onClose={close}
          onSaved={(message, agreement) => {
            saved(message);
            if (agreement.token) setLink({ id: agreement.id, number: agreement.number, token: agreement.token });
            else router.push(`/agreements/${agreement.id}`);
          }}
        />
      ) : null}
      {dialog === "approve" ? (
        <ConfirmBox
          title="Approve this discount?"
          description={`${summary.discountPercent}% is above the ${quotation.discountLimitPercent}% limit. Reason given: ${quotation.discountReason ?? ""}`}
          confirmLabel="Approve discount"
          onClose={close}
          onConfirm={async () => {
            const result = await approveDiscount(summary.id);
            toast(result.ok ? result.message : result.error, !result.ok);
          }}
        />
      ) : null}
      {dialog === "reject" ? (
        <ConfirmBox
          title={`Mark ${summary.number} as rejected?`}
          description={
            quotation.agreement ? `${quotation.agreement.number} is waiting for the client and will be withdrawn.` : "The client has said no to this quotation."
          }
          reasonLabel="Reason given by the client"
          confirmLabel="Mark rejected"
          danger
          onClose={close}
          onConfirm={async (reason) => {
            const result = await rejectQuotation(summary.id, reason);
            toast(result.ok ? result.message : result.error, !result.ok);
          }}
        />
      ) : null}
      {dialog === "delete" ? (
        <ConfirmBox
          title={`Delete ${summary.number}?`}
          description="This draft has not been sent to the client. Deleting it cannot be undone."
          confirmLabel="Delete draft"
          danger
          onClose={close}
          onConfirm={async () => {
            const result = await deleteQuotation(summary.id, summary.enrollmentId, summary.number);
            toast(result.ok ? result.message : result.error, !result.ok);
            if (result.ok) router.push("/quotations");
          }}
        />
      ) : null}
      {link ? (
        <ClientLinkBox
          number={link.number}
          token={link.token}
          onClose={() => {
            setLink(null);
            router.push(`/agreements/${link.id}`);
          }}
        />
      ) : null}
    </>
  );
}

function SendForm({ quotation, onClose, onSaved }: { quotation: Quotation; onClose: () => void; onSaved: (message: string) => void }) {
  const labels = contactLabels(quotation);
  const names = [...labels.keys()];
  const form = useFormModel<SendValues>({ contacts: names.slice(0, 1), channel: "Email", message: "" }, checkSend);
  return (
    <FormOverlay
      form={form}
      title={`Send ${quotation.summary.number}`}
      description="This records that the quotation went to the client. Send the PDF yourself until email from this application is set up."
      submitLabel="Mark as sent"
      onClose={onClose}
      onSubmit={() =>
        form.submit(
          (values) =>
            sendQuotation(
              quotation.summary.id,
              values.contacts.map((name) => labels.get(name)!),
              values,
            ),
          onSaved,
        )
      }
    >
      <Section>
        {names.length ? null : (
          <div className="f s12">
            <Note kind="warn">This client has no contacts. Add one on the company page first.</Note>
          </div>
        )}
        <MultiSelect form={form} name="contacts" label="Send to contacts" required options={names} />
        <SelectInput form={form} name="channel" label="Channel" required placeholder={null} options={["Email", "WhatsApp"]} span={12} />
        <TextArea form={form} name="message" label="Message" optional />
      </Section>
    </FormOverlay>
  );
}

function AcceptForm({
  quotation,
  today,
  onClose,
  onSaved,
}: {
  quotation: Quotation;
  today: string;
  onClose: () => void;
  onSaved: (message: string, agreement: { id: string; number: string; token: string | null }) => void;
}) {
  const form = useFormModel<AcceptValues>(
    { method: "ESignature", signatoryName: "", date: today, file: null, advancePercent: String(quotation.advancePercent) },
    (values) => checkAccept(values, today),
  );
  const paper = form.values.method === "SignedCopy";
  return (
    <FormOverlay
      form={form}
      title="Accept and create agreement"
      description={`${quotation.summary.number}, ${moneyIn(quotation.amounts.total, quotation.summary.currency)}`}
      submitLabel="Create agreement"
      onClose={onClose}
      onSubmit={() => form.submit((values) => acceptQuotation(quotation.summary.id, quotation.summary.enrollmentId, acceptFormData(values)), onSaved)}
    >
      <Section>
        <RadioCards
          form={form}
          name="method"
          label="How will the client sign?"
          required
          options={[
            { value: "ESignature", label: "E-signature link", sub: "The client signs online through a private link" },
            { value: "SignedCopy", label: "Signed copy received", sub: "Upload the agreement the client signed" },
          ]}
        />
        <TextInput form={form} name="signatoryName" label="Signatory name" required />
        <TextInput form={form} name="date" type="date" label={paper ? "Signed on" : "Agreement date"} required max={today} />
        {paper ? <FileInput form={form} name="file" label="Signed agreement" required help={SIGNED_FILE_HELP} /> : null}
        <TextInput form={form} name="advancePercent" label="Advance to collect" numeric prefix="%" required />
      </Section>
    </FormOverlay>
  );
}
