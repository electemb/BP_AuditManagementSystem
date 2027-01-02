import type { Metadata } from "next";
import { Suspense } from "react";
import { Empty, PageSkeleton } from "@/components/ui";
import { api } from "@/lib/api";
import type { ClientEnrollmentForm } from "@/lib/client-types";
import { todayIso } from "@/lib/format";
import { ClientEnrollmentFormScreen, Received } from "./client-form";

export const metadata: Metadata = { title: "Audit enrollment" };

async function ClientEnrollmentContent({ params }: { params: Promise<{ token: string }> }) {
  const { token } = await params;
  const form = await api<ClientEnrollmentForm>(`/public/enrollment-links/${encodeURIComponent(token)}`);
  if (form.ok) {
    return <ClientEnrollmentFormScreen token={token} details={form.data} today={todayIso()} />;
  }
  if (form.problem.code === "enrollment_links.used") {
    return <Received />;
  }

  const expired = form.problem.code === "enrollment_links.expired";
  const missing = form.problem.code === "enrollment_links.not_found";
  return (
    <div className="pn">
      <Empty
        icon={expired ? "clock" : "file-question"}
        title={expired ? "This link has expired" : missing ? "This link is not valid" : "The form could not be opened"}
        description={expired || missing ? "Ask the person who sent it to you for a new one." : form.problem.detail}
      />
    </div>
  );
}

export default function ClientEnrollmentPage(props: { params: Promise<{ token: string }> }) {
  return (
    <>
      <h1 style={{ marginBottom: 16 }}>Audit enrollment</h1>
      <Suspense fallback={<PageSkeleton />}>
        <ClientEnrollmentContent {...props} />
      </Suspense>
    </>
  );
}
