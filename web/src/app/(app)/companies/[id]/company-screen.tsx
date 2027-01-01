"use client";

import { useState } from "react";
import { Cell, Due, Masked, Muted, Tabs } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { Avatar, Button, DescriptionList, Empty, Icon, LinkButton, Note, PageHead, Panel, Pill } from "@/components/ui";
import type { ClientOptions, ClientRights, Company, CompanyListItem, Consent, EnrollmentListItem, KycDocument } from "@/lib/client-types";
import { formatDate, formatDateTime } from "@/lib/format";
import { CONSENT_LABELS } from "../../enrollments/application-model";
import { EnrollmentDialogs, type EnrollmentDialog } from "../../enrollments/enrollment-dialogs";
import { EnrollmentsGrid } from "../../enrollments/enrollments-grid";
import { FacilitiesGrid } from "../../facilities/facilities-grid";
import { FacilityDialogs, type FacilityDialog } from "../../facilities/facility-form";
import { revealContact, revealKycNumber } from "../actions";
import { CompanyDialogs, type CompanyDialog } from "../company-forms";
import { REGION_NAMES } from "../companies-screen";

type Tab = "overview" | "facilities" | "contacts" | "kyc" | "enrollments" | "consent";

export function CompanyScreen({
  company,
  enrollments,
  companies,
  options,
  rights,
}: {
  company: Company;
  /** Enrollments this company asked for or pays for. */
  enrollments: EnrollmentListItem[];
  /** Every company, for the paying party of an enrollment. */
  companies: CompanyListItem[];
  options: ClientOptions;
  rights: ClientRights;
}) {
  const [tab, setTab] = useState<Tab>("overview");
  const [dialog, setDialog] = useState<CompanyDialog | null>(null);
  const [facilityDialog, setFacilityDialog] = useState<FacilityDialog | null>(null);
  const [enrollmentDialog, setEnrollmentDialog] = useState<EnrollmentDialog | null>(null);
  // Anything shown in full is masked again once a dialog closes, so an edit never leaves an old value on screen.
  const [version, setVersion] = useState(0);
  const closeDialog = () => {
    setDialog(null);
    setVersion((current) => current + 1);
  };
  const isBrand = company.relationship === "Brand";
  const canAddFacility = rights.create && !isBrand;

  return (
    <>
      <PageHead
        title={company.tradeName}
        crumbs={[["Companies", "/companies"]]}
        description={
          <>
            {company.legalName} <Pill tone={isBrand ? "vio" : undefined}>{isBrand ? "Paying party" : company.status}</Pill>{" "}
            <Pill tone={company.risk === "Low" ? "ok" : company.risk === "High" ? "bad" : "warn"}>{`${company.risk} risk`}</Pill>
          </>
        }
        actions={
          <>
            {rights.update ? (
              <Button icon="pencil" onClick={() => setDialog({ kind: "edit", company })}>
                Edit
              </Button>
            ) : null}
            {rights.remove ? (
              <Button kind="d" icon="trash-2" onClick={() => setDialog({ kind: "delete", company, facilityCount: company.facilities.length })}>
                Delete
              </Button>
            ) : null}
            {canAddFacility ? (
              <>
                <Button icon="factory" onClick={() => setFacilityDialog({ kind: "add", companyId: company.id })}>
                  Add facility
                </Button>
                <LinkButton kind="p" href={`/enrollments/new?company=${company.id}`}>
                  New enrollment
                </LinkButton>
              </>
            ) : null}
          </>
        }
      />
      <div className="stack">
        <section className="pn">
          <Tabs
            value={tab}
            onChange={setTab}
            tabs={[
              ["overview", "Overview"],
              ["facilities", "Facilities", company.facilities.length],
              ["contacts", "Contacts", company.contacts.length],
              ["kyc", "KYC documents", company.kycDocuments.length],
              ["enrollments", "Enrollments", enrollments.length],
              ["consent", "Consent", company.consents.length],
            ]}
          />
        </section>
        {tab === "overview" ? <Overview company={company} onTab={setTab} /> : null}
        {tab === "facilities" ? <FacilitiesGrid withinCompany facilities={company.facilities} options={options} rights={rights} onDialog={setFacilityDialog} /> : null}
        {tab === "contacts" ? <Contacts key={version} company={company} canUpdate={rights.update} onDialog={setDialog} /> : null}
        {tab === "kyc" ? <KycDocuments key={version} company={company} rights={rights} onDialog={setDialog} /> : null}
        {tab === "enrollments" ? <EnrollmentsGrid withinCompany enrollments={enrollments} rights={rights} onDialog={setEnrollmentDialog} /> : null}
        {tab === "consent" ? <Consents consents={company.consents} /> : null}
      </div>
      <CompanyDialogs dialog={dialog} options={options} userId={rights.userId} canUpdate={rights.update} onClose={closeDialog} afterDelete="/companies" />
      <FacilityDialogs dialog={facilityDialog} options={options} onClose={() => setFacilityDialog(null)} />
      <EnrollmentDialogs
        dialog={enrollmentDialog}
        options={options}
        lookups={{ companies, facilities: company.facilities }}
        onDialog={setEnrollmentDialog}
        onClose={() => setEnrollmentDialog(null)}
      />
    </>
  );
}

const CONSENT_COLUMNS: GridColumn<Consent>[] = [
  { key: "person", label: "Person", value: (consent) => consent.subjectName },
  { key: "purpose", label: "Purpose", value: (consent) => CONSENT_LABELS[consent.purpose] },
  { key: "notice", label: "Notice", value: (consent) => consent.noticeVersion },
  { key: "given", label: "Given", value: (consent) => consent.grantedAt, render: (consent) => <span className="num nw">{formatDateTime(consent.grantedAt)}</span> },
  { key: "channel", label: "Channel", value: (consent) => consent.channel },
  { key: "status", label: "Status", value: () => "Granted", render: () => <Pill>Granted</Pill> },
];

function Consents({ consents }: { consents: Consent[] }) {
  return (
    <Grid
      name="Consent register"
      rows={consents}
      rowId={(consent) => consent.id}
      columns={CONSENT_COLUMNS}
      placeholder="Search person"
      sort={["given", -1]}
      filters={[
        { key: "purpose", label: "Purpose" },
        { key: "channel", label: "Channel" },
      ]}
      empty={["shield-check", "No consent recorded", "Consent is recorded when an enrollment is created."]}
    />
  );
}

function Overview({ company, onTab }: { company: Company; onTab: (tab: Tab) => void }) {
  const isBrand = company.relationship === "Brand";
  const website = company.website ? (/^https?:\/\//.test(company.website) ? company.website : `https://${company.website}`) : null;
  return (
    <div className="cols">
      <div className="c8 stack">
        <Panel title="Company details">
          <DescriptionList
            items={[
              ["Legal name", company.legalName],
              ["Trade name", company.tradeName],
              ["GSTIN or tax ID", company.taxId ? <span className="num">{company.taxId}</span> : null],
              ["Country", company.country],
              ...(company.state ? ([["State", company.state]] as [string, string][]) : []),
              ["City", company.city],
              [
                "Website",
                website ? (
                  <a href={website} target="_blank" rel="noopener">
                    {website.replace(/^https?:\/\//, "")}
                  </a>
                ) : null,
              ],
              ["Data region", REGION_NAMES[company.dataRegion]],
              ["Client since", formatDate(company.clientSince)],
              ["Account owner", company.ownerName],
            ]}
          />
        </Panel>
        {company.dataRegion === "EuropeanUnion" && !company.euTransferAllowed ? (
          <Note kind="bad">
            This client&apos;s data belongs in the EU region, which is not live yet, and the agreement does not allow transfer outside the EU. It cannot be
            enrolled until one of the two changes.
          </Note>
        ) : null}
      </div>
      <div className="c4 stack">
        <Panel
          title="KYC and permits"
          raw={company.kycDocuments.length > 0}
          right={
            <button type="button" className="lk small" onClick={() => onTab("kyc")}>
              View all
            </button>
          }
        >
          {company.kycDocuments.length ? (
            <div className="li">
              {company.kycDocuments.map((document) => (
                <div key={document.id}>
                  <span className="cell">
                    <b>{document.type}</b>
                    <small>{document.expiresOn ? `Expires ${formatDate(document.expiresOn)}` : "No expiry"}</small>
                  </span>
                  <Pill>{document.status}</Pill>
                </div>
              ))}
            </div>
          ) : (
            <p className="muted">{isBrand ? "None needed for a paying brand." : "No documents uploaded yet."}</p>
          )}
        </Panel>
      </div>
    </div>
  );
}

function Contacts({ company, canUpdate, onDialog }: { company: Company; canUpdate: boolean; onDialog: (dialog: CompanyDialog) => void }) {
  return (
    <Panel
      title="Contacts"
      raw
      right={
        canUpdate ? (
          <Button small icon="plus" onClick={() => onDialog({ kind: "contact", company })}>
            Add contact
          </Button>
        ) : null
      }
    >
      {company.contacts.length ? (
        <div className="li">
          {company.contacts.map((contact) => (
            <div key={contact.id} style={{ flexWrap: "wrap" }}>
              <Avatar name={contact.fullName} />
              <span className="cell">
                <b>{contact.fullName}</b>
                <small>{contact.role}</small>
              </span>
              <span style={{ minWidth: 180 }}>
                <Masked
                  value={contact.phone}
                  label={`the phone number of ${contact.fullName}`}
                  canReveal={company.canUnmask}
                  onReveal={(reason) => revealContact(company.id, contact.id, "phone", reason)}
                />
              </span>
              <span style={{ minWidth: 200 }}>
                <Masked
                  value={contact.email}
                  label={`the email of ${contact.fullName}`}
                  canReveal={company.canUnmask}
                  onReveal={(reason) => revealContact(company.id, contact.id, "email", reason)}
                />
              </span>
              {canUpdate ? (
                <span className="row" style={{ gap: 2 }}>
                  <button type="button" className="ib sm" aria-label={`Edit ${contact.fullName}`} title="Edit contact" onClick={() => onDialog({ kind: "contact", company, contact })}>
                    <Icon name="pencil" />
                  </button>
                  <button
                    type="button"
                    className="ib sm del"
                    aria-label={`Delete ${contact.fullName}`}
                    title="Delete contact"
                    onClick={() => onDialog({ kind: "delete-contact", company, contact })}
                  >
                    <Icon name="trash-2" />
                  </button>
                </span>
              ) : null}
            </div>
          ))}
        </div>
      ) : (
        <Empty icon="contact" title="No contacts yet" description="Add the people we deal with at this company." />
      )}
    </Panel>
  );
}

function KycDocuments({ company, rights, onDialog }: { company: Company; rights: ClientRights; onDialog: (dialog: CompanyDialog) => void }) {
  const columns: GridColumn<KycDocument>[] = [
    { key: "type", label: "Document", value: (d) => `${d.type} ${d.fileName}`, render: (d) => <Cell title={d.type} sub={d.fileName} /> },
    {
      key: "number",
      label: "Number",
      noSort: true,
      value: () => "Masked",
      render: (d) => (
        <Masked
          value={d.number}
          label={`the number of the ${d.type}`}
          canReveal={company.canOpenKyc}
          onReveal={(reason) => revealKycNumber(company.id, d.id, reason)}
        />
      ),
    },
    { key: "issued", label: "Issued", value: (d) => d.issuedOn ?? "", render: (d) => (d.issuedOn ? <span className="num nw">{formatDate(d.issuedOn)}</span> : <Muted>Not recorded</Muted>) },
    { key: "expires", label: "Expires", value: (d) => d.expiresOn ?? "", render: (d) => <Due date={d.expiresOn} none="No expiry" /> },
    { key: "verifiedBy", label: "Verified by", value: (d) => d.verifiedByName ?? "", render: (d) => d.verifiedByName ?? <Muted>Not yet</Muted> },
    { key: "status", label: "Status", value: (d) => d.status, render: (d) => <Pill>{d.status}</Pill> },
  ];

  return (
    <>
      <div className="row">
        <span className="sp" />
        {rights.update ? (
          <Button kind="p" icon="upload" onClick={() => onDialog({ kind: "kyc", company })}>
            Upload document
          </Button>
        ) : null}
      </div>
      <Grid
        name={`KYC documents of ${company.tradeName}`}
        rows={company.kycDocuments}
        rowId={(document) => document.id}
        columns={columns}
        placeholder="Search document"
        actions={(document) => [
          company.canOpenKyc && { label: "Open document", icon: "eye", onSelect: () => onDialog({ kind: "open-kyc", company, document }) },
          rights.verifyKyc && !document.verifiedAt && { label: "Mark as verified", icon: "badge-check", onSelect: () => onDialog({ kind: "verify-kyc", company, document }) },
          rights.update && { label: "Edit or replace", icon: "pencil", onSelect: () => onDialog({ kind: "kyc", company, document }) },
          rights.update && { label: "Delete document", icon: "trash-2", danger: true, onSelect: () => onDialog({ kind: "delete-kyc", company, document }) },
        ]}
        empty={["file-check", "No KYC documents yet", "Upload the incorporation certificate, tax registration and permits."]}
      />
    </>
  );
}
