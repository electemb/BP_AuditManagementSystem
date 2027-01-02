import type { Metadata } from "next";
import { Suspense, type ReactNode } from "react";
import { NoAccess, Note, PageHead, PageSkeleton } from "@/components/ui";
import type { ConsentLine, DataRequestList } from "@/lib/admin-types";
import { authedApi } from "@/lib/api";
import type { AuditorList } from "@/lib/auditor-types";
import { PERMISSIONS, can, canAll, getProfile, isAuditor } from "@/lib/auth";
import type { EnrollmentListItem, ExpiringKyc, InvoiceList, Lead, ProformaList, QuotationListItem } from "@/lib/client-types";
import { getClientOptions } from "@/lib/clients";
import { todayIso } from "@/lib/format";
import type { AuditCalendar, AuditList, FindingList, OfferList, PayableList, PortalList, ReviewList, SchemeList } from "@/lib/scheduling-types";
import { asList, isDate, type SearchParams } from "@/lib/search";
import type { Profile } from "@/lib/types";
import { AllocationReport, ComplianceReport, FinanceReport, FindingsReport, PipelineReport, QualityReport, SchedulingReport, UtilisationReport } from "./report-tabs";
import { ReportBar } from "./report-bar";
import { TAB_LABELS, counts, dayOf, type ReportFilter, type ReportTab } from "./report-model";

export const metadata: Metadata = { title: "Reports" };

/** The reports this person can open. Every figure comes from a list they can read, so nothing here shows more than those lists do. */
function tabsFor(profile: Profile): ReportTab[] {
  const all = (permission: string) => canAll(profile, permission);
  const allowed: Record<ReportTab, boolean> = {
    pipeline: can(profile, PERMISSIONS.readLeads) || can(profile, PERMISSIONS.readClients) || can(profile, PERMISSIONS.readQuotations) || all(PERMISSIONS.readScheduling),
    allocation: all(PERMISSIONS.readOffers),
    utilisation: all(PERMISSIONS.readPool) && all(PERMISSIONS.readScheduling),
    scheduling: all(PERMISSIONS.readScheduling),
    quality: all(PERMISSIONS.readReviews),
    findings: all(PERMISSIONS.readPortal),
    finance: can(profile, PERMISSIONS.readBilling),
    // For those who work with clients or auditors. Finance can read both lists, but this is not its work.
    compliance: all(PERMISSIONS.manageData) || can(profile, PERMISSIONS.updateClients) || all(PERMISSIONS.readReviews),
  };
  return (Object.keys(allowed) as ReportTab[]).filter((tab) => allowed[tab]);
}

/** Reads a list, or gives null when this person may not read it. A list that fails to load stops the report: a missing part would look like a zero. */
async function read<T>(allowed: boolean, path: string): Promise<T | null> {
  if (!allowed) return null;
  const result = await authedApi<T>(path);
  if (!result.ok) throw new Error(result.problem.detail);
  return result.data;
}

const named = (rows: { schemeName: string }[] | null | undefined) => (rows ?? []).map((row) => row.schemeName);

async function build(tab: ReportTab, profile: Profile, filter: ReportFilter, known: { code: string; name: string }[]): Promise<{ schemes: string[]; body: ReactNode }> {
  const all = (permission: string) => canAll(profile, permission);
  const mayAudits = all(PERMISSIONS.readScheduling);
  const schemesOf = (names: string[]) => [...new Set([...known.map((scheme) => scheme.name), ...names])];
  const inAudits = (list: AuditList | null) => list?.items.filter((audit) => counts(filter, audit.schemeName, audit.openedOn)) ?? null;

  switch (tab) {
    case "pipeline": {
      const [leads, enrollments, quotations, proformas, audits] = await Promise.all([
        read<Lead[]>(can(profile, PERMISSIONS.readLeads), "/leads"),
        read<EnrollmentListItem[]>(can(profile, PERMISSIONS.readClients), "/enrollments"),
        read<QuotationListItem[]>(can(profile, PERMISSIONS.readQuotations), "/quotations"),
        read<ProformaList>(can(profile, PERMISSIONS.readBilling), "/proformas"),
        read<AuditList>(mayAudits, "/audits"),
      ]);
      const nameOf = new Map(known.map((scheme) => [scheme.code, scheme.name]));
      return {
        schemes: schemesOf([...named(enrollments), ...named(quotations), ...named(audits?.items)]),
        body: (
          <PipelineReport
            leads={
              leads
                ?.filter((lead) => counts(filter, lead.schemeCode && (nameOf.get(lead.schemeCode) ?? lead.schemeCode), dayOf(lead.createdAt)))
                .map((lead) => ({ stage: lead.stage, value: lead.estimatedValue ?? 0 })) ?? null
            }
            enrollments={enrollments?.filter((row) => counts(filter, row.schemeName, row.submittedOn)).map((row) => row.status) ?? null}
            quotations={quotations?.filter((row) => counts(filter, row.schemeName, row.quotedOn)).map(({ status, currency, total }) => ({ status, currency, total })) ?? null}
            awaitingPayment={proformas?.items.filter((row) => counts(filter, row.schemeName, row.issuedOn) && row.status !== "Paid" && !row.hasCreditException && !row.invoiceId).length ?? null}
            audits={inAudits(audits)?.map((audit) => audit.status) ?? null}
          />
        ),
      };
    }
    case "allocation": {
      const [offers, audits] = await Promise.all([read<OfferList>(true, "/offers"), read<AuditList>(mayAudits, "/audits")]);
      return {
        schemes: schemesOf([...named(offers?.items), ...named(audits?.items)]),
        body: (
          <AllocationReport
            offers={offers!.items.filter((offer) => counts(filter, offer.schemeName, offer.sentOn.length > 10 ? dayOf(offer.sentOn) : offer.sentOn))}
            unassigned={inAudits(audits)?.filter((audit) => audit.status === "ReadyToSchedule").length ?? null}
          />
        ),
      };
    }
    case "utilisation": {
      const [auditors, audits, calendar] = await Promise.all([
        read<AuditorList>(true, "/auditors"),
        read<AuditList>(true, "/audits"),
        read<AuditCalendar>(true, "/audits/calendar"),
      ]);
      // An audit counts on the day of the visit. That day is no secret once the auditor has arrived.
      const visited = audits!.items.filter(
        (audit) => !["ReadyToSchedule", "Scheduled", "Cancelled"].includes(audit.status) && audit.date.firstDay && counts(filter, audit.schemeName, audit.date.firstDay),
      );
      return {
        schemes: schemesOf(named(audits!.items)),
        body: (
          <UtilisationReport
            filter={filter}
            auditors={auditors!.items.filter((auditor) => auditor.status === "Active").map(({ id, fullName, type }) => ({ id, name: fullName, type }))}
            visits={visited.map((audit) => ({ auditorId: audit.auditorId, manDays: audit.manDays }))}
            leave={calendar!.auditors.map(({ auditorId, leave }) => ({ auditorId, leave }))}
          />
        ),
      };
    }
    case "scheduling": {
      const audits = (await read<AuditList>(true, "/audits"))!;
      return { schemes: schemesOf(named(audits.items)), body: <SchedulingReport audits={inAudits(audits)!} /> };
    }
    case "quality": {
      const [reviews, portal, audits] = await Promise.all([
        read<ReviewList>(true, "/reviews"),
        read<PortalList>(all(PERMISSIONS.readPortal), "/portal"),
        read<AuditList>(mayAudits, "/audits"),
      ]);
      const days = new Map(audits?.items.map((audit) => [audit.auditId, audit.date.lastDay]));
      return {
        schemes: schemesOf([...named(reviews?.items), ...named(portal?.items)]),
        body: (
          <QualityReport
            reviews={reviews!.items.filter((review) => counts(filter, review.schemeName, dayOf(review.sentAt)))}
            released={
              portal?.items
                .filter((row) => row.publishedOn && counts(filter, row.schemeName, row.publishedOn))
                .flatMap((row) => {
                  const lastDay = days.get(row.auditId);
                  return lastDay && row.publishedOn ? [{ lastDay, publishedOn: row.publishedOn }] : [];
                }) ?? []
            }
          />
        ),
      };
    }
    case "findings": {
      const list = (await read<FindingList>(true, "/findings"))!;
      return { schemes: schemesOf(named(list.items)), body: <FindingsReport items={list.items.filter((finding) => counts(filter, finding.schemeName, finding.raisedOn))} /> };
    }
    case "finance": {
      const [invoices, payables] = await Promise.all([
        read<InvoiceList>(true, "/invoices"),
        read<PayableList>(all(PERMISSIONS.readPayables), "/payables"),
      ]);
      const schemes = schemesOf(named(invoices!.items));
      return {
        schemes,
        body: (
          <FinanceReport
            schemes={schemes}
            lastDay={filter.to && filter.to < todayIso() ? filter.to : todayIso()}
            invoices={invoices!.items.filter((invoice) => counts(filter, invoice.schemeName, invoice.issuedOn))}
            auditorCost={
              payables?.items.filter((payable) => counts(filter, payable.scheme, payable.raisedOn)).reduce((total, payable) => total + payable.fee + payable.expenses, 0) ?? null
            }
          />
        ),
      };
    }
    case "compliance": {
      const mayData = all(PERMISSIONS.manageData);
      const [consents, requests, kyc, auditors] = await Promise.all([
        read<ConsentLine[]>(mayData, "/consents"),
        read<DataRequestList>(mayData, "/data-requests"),
        read<ExpiringKyc[]>(can(profile, PERMISSIONS.readClients), "/companies/kyc-expiring"),
        read<AuditorList>(all(PERMISSIONS.readPool), "/auditors"),
      ]);
      return {
        schemes: [],
        body: (
          <ComplianceReport
            consents={consents ? { active: consents.filter((consent) => !consent.withdrawnAt).length, withdrawn: consents.filter((consent) => consent.withdrawnAt).length } : null}
            openRequests={requests ? requests.items.filter((request) => request.status !== "Completed").length : null}
            kyc={kyc}
            qualifications={
              auditors?.items
                .filter((auditor) => auditor.status !== "Ended")
                .flatMap((auditor) =>
                  auditor.qualifications.map((qualification) => ({
                    id: qualification.id,
                    auditorId: auditor.id,
                    name: auditor.fullName,
                    scheme: qualification.schemeName,
                    validTo: qualification.validTo,
                    status: qualification.status,
                  })),
                ) ?? null
            }
          />
        ),
      };
    }
  }
}

async function ReportsContent({ searchParams }: { searchParams: SearchParams }) {
  const [profile, query] = await Promise.all([getProfile(), searchParams]);
  const tabs = isAuditor(profile) ? [] : tabsFor(profile);
  if (!tabs.length) return <NoAccess />;

  const tab = tabs.find((key) => key === query.tab) ?? tabs[0];
  const filter: ReportFilter = { schemes: asList(query.scheme), from: isDate(query.from) ? query.from : "", to: isDate(query.to) ? query.to : "" };
  const known =
    can(profile, PERMISSIONS.readLeads) || can(profile, PERMISSIONS.readClients)
      ? (await getClientOptions()).schemes
      : ((await read<SchemeList>(can(profile, PERMISSIONS.readSchemes), "/schemes"))?.items.filter((scheme) => scheme.status === "Live") ?? []);

  let report: Awaited<ReturnType<typeof build>>;
  try {
    report = await build(tab, profile, filter, known);
  } catch (error) {
    if (!(error instanceof Error) || "digest" in error) throw error;
    report = { schemes: known.map((scheme) => scheme.name), body: <Note kind="bad">The report could not be made. {error.message}</Note> };
  }

  return (
    <>
      <PageHead title="Reports" description="Figures follow your role. Secret dates never appear in reports or exports." />
      <ReportBar tab={tab} tabs={tabs.map((key) => [key, TAB_LABELS[key]])} schemes={report.schemes} filter={filter} />
      {report.body}
    </>
  );
}

export default function ReportsPage({ searchParams }: { searchParams: SearchParams }) {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <ReportsContent searchParams={searchParams} />
    </Suspense>
  );
}
