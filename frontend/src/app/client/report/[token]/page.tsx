import type { Metadata } from "next";
import { Suspense } from "react";
import { Due } from "@/components/data";
import { DescriptionList, Empty, Icon, PageSkeleton, Panel, Pill } from "@/components/ui";
import { api } from "@/lib/api";
import { formatDate } from "@/lib/format";
import type { ClientReport } from "@/lib/scheduling-types";

// The address holds the secret of the link, so it is not passed on to other sites.
export const metadata: Metadata = { title: "Audit report", referrer: "no-referrer", robots: { index: false } };

const PROBLEMS: Record<string, [icon: string, title: string]> = {
  "report_links.expired": ["clock", "This link has expired"],
  "report_links.not_found": ["file-question", "This link is not valid"],
};

async function ClientReportContent({ params }: { params: Promise<{ token: string }> }) {
  const { token } = await params;
  const result = await api<ClientReport>(`/public/report-links/${encodeURIComponent(token)}`);
  if (!result.ok) {
    const [icon, title] = PROBLEMS[result.problem.code ?? ""] ?? ["file-question", "The report could not be opened"];
    return (
      <div className="pn">
        <Empty icon={icon} title={title} description={result.problem.code ? "Ask the person who sent it to you for a new one." : result.problem.detail} />
      </div>
    );
  }

  const report = result.data;
  return (
    <>
      <h1 style={{ marginBottom: 16 }}>Your audit report is ready</h1>
      <Panel
        title={report.facilityName}
        footer={
          <>
            <a className="b p" href={`/client/report/${encodeURIComponent(token)}/file`}>
              <Icon name="file-text" />
              Download report
            </a>
            <span className="muted small">This link expires on {formatDate(report.expiresAt)}.</span>
          </>
        }
      >
        <DescriptionList
          items={[
            ["Audit", report.schemeName],
            ["Facility", report.facilityName],
            ["Published", formatDate(report.publishedOn)],
            [`${report.portalName} reference`, report.reference],
          ]}
        />
      </Panel>
      {report.findings.length ? (
        <div style={{ marginTop: 16 }}>
          <Panel title="Findings to fix" description={`Send your corrective actions on ${report.portalName}, not here.`} raw>
            <div className="li">
              {report.findings.map((finding, index) => (
                <div key={index}>
                  <span className="cell sp">
                    <b>{finding.title}</b>
                    <small>{finding.severity}</small>
                  </span>
                  <Due date={finding.dueOn} done={finding.status === "Closed"} />
                  <Pill>{finding.overdue ? "Overdue" : finding.status}</Pill>
                </div>
              ))}
            </div>
          </Panel>
        </div>
      ) : null}
    </>
  );
}

export default function ClientReportPage(props: { params: Promise<{ token: string }> }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <ClientReportContent {...props} />
    </Suspense>
  );
}
