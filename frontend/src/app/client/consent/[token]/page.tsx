import type { Metadata } from "next";
import { Suspense } from "react";
import { Empty, PageSkeleton } from "@/components/ui";
import type { ClientConsentPage } from "@/lib/admin-types";
import { api } from "@/lib/api";
import { ConsentPanel } from "./consent-panel";

export const metadata: Metadata = { title: "Your consent" };

const PROBLEMS: Record<string, [icon: string, title: string]> = {
  "consent_links.expired": ["clock", "This link has expired"],
  "consent_links.not_found": ["file-question", "This link is not valid"],
};

async function ClientConsentContent({ params }: { params: Promise<{ token: string }> }) {
  const { token } = await params;
  const result = await api<ClientConsentPage>(`/public/consent-links/${encodeURIComponent(token)}`);
  if (!result.ok) {
    const [icon, title] = PROBLEMS[result.problem.code ?? ""] ?? ["file-question", "The page could not be opened"];
    return (
      <div className="pn">
        <Empty icon={icon} title={title} description={result.problem.code ? "Ask the person who sent it to you for a new one." : result.problem.detail} />
      </div>
    );
  }
  return <ConsentPanel token={token} page={result.data} />;
}

export default function ClientConsentLinkPage(props: { params: Promise<{ token: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <ClientConsentContent {...props} />
    </Suspense>
  );
}
