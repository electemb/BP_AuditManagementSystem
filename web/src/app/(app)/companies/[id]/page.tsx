import type { Metadata } from "next";
import { Suspense } from "react";
import { Empty, LinkButton, NoAccess, Note, PageSkeleton } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import type { Company, CompanyListItem, EnrollmentListItem } from "@/lib/client-types";
import { clientRights, getClientOptions } from "@/lib/clients";
import { CompanyScreen } from "./company-screen";

export const metadata: Metadata = { title: "Company" };

async function CompanyContent({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readClients)) {
    return <NoAccess />;
  }

  const [company, enrollments, companies, options] = await Promise.all([
    authedApi<Company>(`/companies/${encodeURIComponent(id)}`),
    authedApi<EnrollmentListItem[]>(`/enrollments?companyId=${encodeURIComponent(id)}`),
    authedApi<CompanyListItem[]>("/companies"),
    getClientOptions(),
  ]);
  if (!company.ok) {
    return company.problem.status === 404 || company.problem.status === 400 ? (
      <div className="pn">
        <Empty icon="file-question" title="This company was not found" description="It may have been removed, or the link is old.">
          <LinkButton href="/companies">Back to the list</LinkButton>
        </Empty>
      </div>
    ) : (
      <Note kind="bad">{company.problem.detail}</Note>
    );
  }

  return (
    <CompanyScreen
      company={company.data}
      enrollments={enrollments.ok ? enrollments.data : []}
      companies={companies.ok ? companies.data : []}
      options={options}
      rights={clientRights(profile)}
    />
  );
}

export default function CompanyPage(props: { params: Promise<{ id: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CompanyContent {...props} />
    </Suspense>
  );
}
