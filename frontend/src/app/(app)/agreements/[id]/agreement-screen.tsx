"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { AgreementDocument } from "@/components/documents";
import { FileInput, FormOverlay, Section, TextInput, useFormModel } from "@/components/fields";
import { ConfirmBox, useToast } from "@/components/overlay";
import { Button, DescriptionList, Note, PageHead, Panel, Pill } from "@/components/ui";
import type { Agreement } from "@/lib/client-types";
import { downloadFile } from "@/lib/download";
import { formatDate } from "@/lib/format";
import { AGREEMENT_LABELS, SIGNED_FILE_HELP, checkSignature, signatureFormData, type SignatureValues } from "../../quotations/quotation-model";
import { createProforma } from "../../proformas/actions";
import { PROFORMA_LABELS } from "../../proformas/billing-model";
import { issueAgreementLink, recordSignature } from "../actions";
import { ClientLinkBox } from "../link-box";

/** One offer agreement: the document, who signed it and how (SRS FR-QT-04 and 05). */
export function AgreementScreen({ agreement, today }: { agreement: Agreement; today: string }) {
  const toast = useToast();
  const router = useRouter();
  const [dialog, setDialog] = useState<"link" | "sign" | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const { summary, terms } = agreement;
  const signedOnPaper = Boolean(agreement.signedFileName);

  async function openCopy() {
    const message = await downloadFile(`/agreements/${summary.id}/file`, {}, agreement.signedFileName ?? "signed-agreement");
    toast(message ?? `${agreement.signedFileName} downloaded`, Boolean(message));
  }

  async function raiseProforma() {
    const result = await createProforma(summary.id);
    toast(result.ok ? result.message : result.error, !result.ok);
    if (result.ok) router.push(`/proformas/${result.data}`);
  }

  return (
    <>
      <PageHead
        title={summary.number}
        crumbs={[["Agreements", "/agreements"]]}
        description={
          <>
            <Link href={`/companies/${summary.companyId}`}>{terms.clientLegalName}</Link> <Pill>{AGREEMENT_LABELS[summary.status]}</Pill>
          </>
        }
        actions={
          <>
            <Button icon="printer" onClick={() => window.print()}>
              Print or save as PDF
            </Button>
            {agreement.canSign ? (
              <>
                <Button icon="link" onClick={() => setDialog("link")}>
                  New client link
                </Button>
                <Button kind="p" onClick={() => setDialog("sign")}>
                  Record signature
                </Button>
              </>
            ) : null}
            {agreement.canCreateProforma ? (
              <Button kind="p" icon="receipt" onClick={() => void raiseProforma()}>
                Create proforma
              </Button>
            ) : null}
          </>
        }
      />
      <div className="fl">
        <AgreementDocument
          number={summary.number}
          status={summary.status}
          terms={terms}
          agreementDate={agreement.agreementDate}
          signedOn={summary.signedOn}
          signedByName={agreement.signedByName}
          signedOnPaper={signedOnPaper}
        />
        <aside className="stack">
          {summary.status === "AwaitingClient" ? (
            <Note kind="warn">
              Waiting for {agreement.signatoryName} to sign.
              {agreement.linkExpiresAt ? ` The signing link works until ${formatDate(agreement.linkExpiresAt)}.` : ""}
            </Note>
          ) : summary.status === "Signed" ? (
            <Note kind="ok" icon="lock">
              Locked on {formatDate(summary.signedOn)}. Changes need a new agreement.
            </Note>
          ) : (
            <Note kind="warn">Withdrawn, because the quotation was revised or rejected before the client signed. Its signing link no longer works.</Note>
          )}
          <Panel title="Linked records">
            <DescriptionList
              one
              items={[
                ["Quotation", <Link key="quotation" href={`/quotations/${summary.quotationId}`}>{summary.quotationNumber}</Link>],
                ["Enrollment", <Link key="enrollment" href={`/enrollments/${agreement.enrollmentId}`}>{agreement.enrollmentNumber}</Link>],
                ...(agreement.proforma
                  ? ([
                      [
                        "Proforma",
                        <span key="proforma" className="row" style={{ gap: 6, flexWrap: "wrap" }}>
                          <Link href={`/proformas/${agreement.proforma.id}`}>{agreement.proforma.number}</Link>
                          <Pill>{PROFORMA_LABELS[agreement.proforma.status]}</Pill>
                        </span>,
                      ],
                    ] as [string, React.ReactNode][])
                  : []),
                ["Audit", "Not created"],
                ["Signatory", agreement.signedByName ?? agreement.signatoryName],
                ["Advance to collect", `${agreement.advancePercent}%`],
                ...(agreement.signedFileName
                  ? ([
                      [
                        "Signed copy",
                        <button key="copy" type="button" className="lk" onClick={() => void openCopy()}>
                          {agreement.signedFileName}
                        </button>,
                      ],
                    ] as [string, React.ReactNode][])
                  : []),
              ]}
            />
          </Panel>
        </aside>
      </div>
      {dialog === "link" ? (
        <ConfirmBox
          title="Make a new signing link?"
          description="Any link you sent to the client earlier stops working. Send them the new one."
          confirmLabel="Make new link"
          onClose={() => setDialog(null)}
          onConfirm={async () => {
            const result = await issueAgreementLink(summary.id);
            if (result.ok) setToken(result.data);
            else toast(result.error, true);
          }}
        />
      ) : null}
      {dialog === "sign" ? (
        <SignatureForm
          agreement={agreement}
          today={today}
          onClose={() => setDialog(null)}
          onSaved={(message) => {
            setDialog(null);
            toast(message);
          }}
        />
      ) : null}
      {token ? <ClientLinkBox number={summary.number} token={token} onClose={() => setToken(null)} /> : null}
    </>
  );
}

function SignatureForm({ agreement, today, onClose, onSaved }: { agreement: Agreement; today: string; onClose: () => void; onSaved: (message: string) => void }) {
  const form = useFormModel<SignatureValues>({ date: today, file: null }, (values) => checkSignature(values, today));
  return (
    <FormOverlay
      form={form}
      title="Record signature"
      description={`Upload the copy of ${agreement.summary.number} that ${agreement.signatoryName} signed. The agreement is then locked.`}
      submitLabel="Record signature"
      onClose={onClose}
      onSubmit={() => form.submit((values) => recordSignature(agreement.summary.id, signatureFormData(values)), onSaved)}
    >
      <Section>
        <TextInput form={form} name="date" type="date" label="Signed on" required max={today} />
        <FileInput form={form} name="file" label="Signed agreement" required help={SIGNED_FILE_HELP} />
      </Section>
    </FormOverlay>
  );
}
