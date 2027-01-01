import type { Metadata } from "next";
import { Suspense } from "react";
import { AgreementDocument } from "@/components/documents";
import { Empty, Note, PageSkeleton } from "@/components/ui";
import { api } from "@/lib/api";
import type { ClientAgreement } from "@/lib/client-types";
import { formatDate } from "@/lib/format";
import { PrintButton, SignPanel } from "./sign-form";

export const metadata: Metadata = { title: "Agreement" };

const PROBLEMS: Record<string, [icon: string, title: string]> = {
  "agreement_links.expired": ["clock", "This link has expired"],
  "agreement_links.not_found": ["file-question", "This link is not valid"],
  "agreement_links.withdrawn": ["file-x", "This agreement was replaced"],
};

async function ClientAgreementContent({ params }: { params: Promise<{ token: string }> }) {
  const { token } = await params;
  const result = await api<ClientAgreement>(`/public/agreement-links/${encodeURIComponent(token)}`);
  if (!result.ok) {
    const [icon, title] = PROBLEMS[result.problem.code ?? ""] ?? ["file-question", "The agreement could not be opened"];
    return (
      <div className="pn">
        <Empty icon={icon} title={title} description={result.problem.code ? "Ask the person who sent it to you for a new one." : result.problem.detail} />
      </div>
    );
  }

  const agreement = result.data;
  const signed = agreement.status === "Signed";
  const document = (
    <AgreementDocument
      number={agreement.number}
      status={agreement.status}
      terms={agreement.terms}
      agreementDate={agreement.agreementDate}
      signedOn={agreement.signedOn}
      signedByName={agreement.signedByName}
    />
  );
  return (
    <>
      <h1 className="noprint" style={{ marginBottom: 16 }}>
        {signed ? "Your agreement" : "Review and sign"}
      </h1>
      {signed ? (
        <div className="stack">
          <div className="noprint">
            <Note kind="ok" icon="lock">
              Signed on {formatDate(agreement.signedOn)}. This agreement is locked.
            </Note>
          </div>
          {document}
          <div className="noprint">
            <PrintButton />
          </div>
        </div>
      ) : (
        <div className="stack">
          {document}
          <SignPanel token={token} company={agreement.terms.clientLegalName} />
        </div>
      )}
    </>
  );
}

export default function ClientAgreementPage(props: { params: Promise<{ token: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <ClientAgreementContent {...props} />
    </Suspense>
  );
}
