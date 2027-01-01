"use client";

import Link from "next/link";
import { useState } from "react";
import { Masked, Tabs } from "@/components/data";
import { ConfirmBox, useToast } from "@/components/overlay";
import { Avatar, Button, DescriptionList, Icon, LinkButton, Note, PageHead, Panel, Pill } from "@/components/ui";
import type { Auditor, AuditorOptions, AvailabilityPeriod, OnboardingStep, Qualification } from "@/lib/auditor-types";
import { downloadFile } from "@/lib/download";
import { formatDate, moneyIn, plural } from "@/lib/format";
import { completeStep, removeDates, revealAuditor } from "../actions";
import { DatesForm, EndEngagement, QualificationForm, RemoveQualification } from "../auditor-dialogs";
import { FEE_LABELS, QUALIFICATION_LABELS } from "../auditor-model";

type Tab = "profile" | "qualifications" | "availability" | "terms";

type Dialog =
  | { kind: "end" | "idDocument" }
  | { kind: "qualification"; qualification?: Qualification }
  | { kind: "removeQualification"; qualification: Qualification }
  | { kind: "dates"; dates: "Leave" | "Available" }
  | { kind: "removeDates"; period: AvailabilityPeriod }
  | { kind: "step"; step: OnboardingStep; label: string };

const QUALIFICATION_TONES = { Valid: "ok", Expiring: "warn", Expired: "bad" } as const;

const days = (period: AvailabilityPeriod) =>
  period.from === period.to ? formatDate(period.from) : `${formatDate(period.from)} to ${formatDate(period.to)}`;

/** One auditor: profile, qualifications, leave and availability, and for an external auditor the fee, KYC and bank details. */
export function AuditorScreen({ auditor, options }: { auditor: Auditor; options: AuditorOptions }) {
  const toast = useToast();
  const [tab, setTab] = useState<Tab>("profile");
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const { can } = auditor;
  const external = auditor.type === "External";
  const close = () => setDialog(null);
  const saved = (message: string) => {
    setDialog(null);
    toast(message);
  };
  const report = (result: { ok: true; message: string } | { ok: false; error: string }) => toast(result.ok ? result.message : result.error, !result.ok);

  const openProof = async (qualification: Qualification) => {
    const message = await downloadFile(`/auditors/${auditor.id}/qualifications/${qualification.id}/file`, {}, qualification.proofFileName ?? "qualification-proof");
    if (message) toast(message, true);
  };

  const reveal = (field: "phone" | "email" | "pan" | "account") => (reason: string) => revealAuditor(auditor.id, field, reason);
  const leave = auditor.availability.filter((period) => period.kind === "Leave");
  const available = auditor.availability.filter((period) => period.kind === "Available");

  const steps: { key: OnboardingStep | "Bank"; label: string; done: boolean }[] = auditor.onboarding
    ? [
        { key: "Kyc", label: "KYC verified", done: auditor.onboarding.kyc },
        { key: "Terms", label: "Terms signed", done: auditor.onboarding.terms },
        { key: "Nda", label: "Confidentiality agreement signed", done: auditor.onboarding.nda },
        { key: "Bank", label: "Bank details added", done: auditor.onboarding.bank },
      ]
    : [];

  const periods = (items: AvailabilityPeriod[], none: string) =>
    items.length ? (
      <div className="li">
        {items.map((period) => (
          <div key={period.id}>
            <Icon name={period.kind === "Leave" ? "calendar-off" : "calendar-check"} />
            <span className="cell">
              <b>{days(period)}</b>
              {period.kind === "Leave" ? <small>{period.label}</small> : null}
            </span>
            {can.update ? (
              <button type="button" className="ib" aria-label={`Remove ${days(period)}`} title="Remove" onClick={() => setDialog({ kind: "removeDates", period })}>
                <Icon name="trash-2" />
              </button>
            ) : null}
          </div>
        ))}
      </div>
    ) : (
      <div className="bd">
        <p className="muted">{none}</p>
      </div>
    );

  return (
    <>
      <PageHead
        title={auditor.fullName}
        crumbs={[["Auditor pool", "/auditors"]]}
        description={
          <span className="row wrap" style={{ gap: 8 }}>
            <Pill>{auditor.type}</Pill>
            <Pill>{auditor.status}</Pill>
            <span>{auditor.baseCity}</span>
          </span>
        }
        actions={
          can.update ? (
            <>
              {auditor.status === "Active" ? (
                <Button kind="d" icon="user-x" onClick={() => setDialog({ kind: "end" })}>
                  End engagement
                </Button>
              ) : null}
              <LinkButton kind="p" icon="pencil" href={`/auditors/${auditor.id}/edit`}>
                Edit
              </LinkButton>
            </>
          ) : null
        }
      />
      <div className="stack">
        <Tabs
          value={tab}
          onChange={setTab}
          tabs={[
            ["profile", "Profile"],
            ["qualifications", "Qualifications", auditor.qualifications.length],
            ["availability", "Availability"],
            ...(external && auditor.terms ? ([["terms", "Terms and bank"]] as [Tab, string][]) : []),
          ]}
        />

        {tab === "profile" ? (
          <div className="cols">
            <div className="c8 stack">
              {auditor.status === "Ended" ? (
                <Note kind="warn">
                  The engagement ended on {formatDate(auditor.endedOn)}.{auditor.endReason ? ` Reason: ${auditor.endReason}` : ""}
                </Note>
              ) : null}
              {auditor.status === "Onboarding" && steps.length ? (
                <Panel title="Onboarding" description="No offers until every step is complete." raw>
                  <div className="li">
                    {steps.map((step) => (
                      <div key={step.key}>
                        <Icon name={step.done ? "circle-check" : "circle-dashed"} className={step.done ? "ok-t" : "muted"} />
                        <span className="cell">
                          <b>{step.label}</b>
                        </span>
                        {step.done ? (
                          <Pill tone="ok">Done</Pill>
                        ) : !can.update ? (
                          <Pill tone="warn">Pending</Pill>
                        ) : step.key === "Bank" ? (
                          <LinkButton small href={`/auditors/${auditor.id}/edit`}>
                            Add in the form
                          </LinkButton>
                        ) : (
                          <Button small onClick={() => setDialog({ kind: "step", step: step.key as OnboardingStep, label: step.label })}>
                            Mark as done
                          </Button>
                        )}
                      </div>
                    ))}
                  </div>
                </Panel>
              ) : null}
              <Panel title="Profile">
                <div className="row" style={{ gap: 14, marginBottom: 16 }}>
                  <Avatar name={auditor.fullName} size="lg" />
                  <span className="cell">
                    <b>{auditor.fullName}</b>
                    <small>{auditor.firmName ?? (external ? "Freelance" : "Employee of the consultancy")}</small>
                  </span>
                </div>
                <DescriptionList
                  items={[
                    ["Type", auditor.type],
                    [
                      "Engagement",
                      auditor.firmName ? (
                        <Link key="firm" href="/audit-firms">
                          {auditor.firmName}
                        </Link>
                      ) : external ? (
                        "Freelance"
                      ) : (
                        "Employee"
                      ),
                    ],
                    ["Base city", auditor.baseCity],
                    ["Languages", auditor.languages.join(", ")],
                    ["Regions covered", auditor.regions.join(", ")],
                    ["Mobile", <Masked key="phone" value={auditor.phone} label={`the mobile number of ${auditor.fullName}`} canReveal={can.revealContact} onReveal={reveal("phone")} />],
                    ["Email", <Masked key="email" value={auditor.email} label={`the email of ${auditor.fullName}`} canReveal={can.revealContact} onReveal={reveal("email")} />],
                    ["In the pool since", formatDate(auditor.joinedOn)],
                  ]}
                />
              </Panel>
            </div>
            <div className="c4 stack">
              <Panel title="Declared conflicts" description="Companies this auditor must not audit." raw={auditor.conflicts.length > 0}>
                {auditor.conflicts.length ? (
                  <div className="li">
                    {auditor.conflicts.map((conflict) => (
                      <div key={conflict.id}>
                        <Icon name="shield-alert" />
                        <span className="cell">
                          <b>
                            <Link href={`/companies/${conflict.companyId}`}>{conflict.companyName}</Link>
                          </b>
                          <small>
                            {conflict.reason}. Declared {formatDate(conflict.declaredOn)}
                          </small>
                        </span>
                      </div>
                    ))}
                  </div>
                ) : (
                  <p className="muted">No conflicts declared.</p>
                )}
              </Panel>
            </div>
          </div>
        ) : null}

        {tab === "qualifications" ? (
          <Panel
            title="Scheme qualifications"
            description="Work is offered only on schemes where the qualification covers the audit date."
            raw={auditor.qualifications.length > 0}
            right={
              can.update ? (
                <Button small icon="plus" onClick={() => setDialog({ kind: "qualification" })}>
                  Add qualification
                </Button>
              ) : null
            }
          >
            {auditor.qualifications.length ? (
              <div className="li">
                {auditor.qualifications.map((item) => (
                  <div key={item.id} style={{ flexWrap: "wrap" }}>
                    <Icon name="badge-check" />
                    <span className="cell">
                      <b>{item.schemeName}</b>
                      <small>
                        <span className="num">{item.registrationNumber}</span>, {formatDate(item.validFrom)} to {formatDate(item.validTo)}
                      </small>
                    </span>
                    <Pill tone={QUALIFICATION_TONES[item.status]}>{QUALIFICATION_LABELS[item.status]}</Pill>
                    {item.proofFileName ? (
                      <button type="button" className="ib" aria-label={`Open the proof for ${item.schemeName}`} title="Open proof" onClick={() => openProof(item)}>
                        <Icon name="download" />
                      </button>
                    ) : null}
                    {can.update ? (
                      <>
                        <button type="button" className="ib" aria-label={`Edit ${item.schemeName}`} title="Edit" onClick={() => setDialog({ kind: "qualification", qualification: item })}>
                          <Icon name="pencil" />
                        </button>
                        <button
                          type="button"
                          className="ib"
                          aria-label={`Remove ${item.schemeName}`}
                          title="Remove"
                          onClick={() => setDialog({ kind: "removeQualification", qualification: item })}
                        >
                          <Icon name="trash-2" />
                        </button>
                      </>
                    ) : null}
                  </div>
                ))}
              </div>
            ) : (
              <p className="muted">No qualifications yet. This auditor cannot be offered any audit.</p>
            )}
          </Panel>
        ) : null}

        {tab === "availability" ? (
          <div className="cols">
            <div className="c6">
              <Panel
                title="Leave"
                description={leave.length ? plural(leave.length, "period") : undefined}
                raw
                right={
                  can.update ? (
                    <Button small icon="plus" onClick={() => setDialog({ kind: "dates", dates: "Leave" })}>
                      Add leave
                    </Button>
                  ) : null
                }
              >
                {periods(leave, "No leave recorded.")}
              </Panel>
            </div>
            <div className="c6">
              <Panel
                title="Declared availability"
                raw
                right={
                  external && can.update ? (
                    <Button small icon="plus" onClick={() => setDialog({ kind: "dates", dates: "Available" })}>
                      Add availability
                    </Button>
                  ) : null
                }
              >
                {external ? (
                  periods(available, "No days declared yet.")
                ) : (
                  <div className="bd">
                    <p className="muted">Employees are available on working days unless on leave or on an audit.</p>
                  </div>
                )}
              </Panel>
            </div>
          </div>
        ) : null}

        {tab === "terms" && auditor.terms ? (
          <div className="cols">
            <div className="c6">
              <Panel title="Terms and KYC">
                <DescriptionList
                  one
                  items={[
                    ["Fee", `${moneyIn(auditor.terms.rate, auditor.terms.currency)} ${FEE_LABELS[auditor.terms.feeBasis].toLowerCase()}`],
                    [
                      "Rate valid",
                      auditor.terms.rateValidFrom || auditor.terms.rateValidTo
                        ? `${auditor.terms.rateValidFrom ? formatDate(auditor.terms.rateValidFrom) : "Any date"} to ${auditor.terms.rateValidTo ? formatDate(auditor.terms.rateValidTo) : "no end date"}`
                        : "No dates set",
                    ],
                    ["Terms signed", auditor.onboarding?.terms ? "Yes" : "No"],
                    ["Confidentiality agreement", auditor.onboarding?.nda ? "Signed" : "Not signed"],
                    ["KYC", auditor.onboarding?.kyc ? "Verified" : "Not verified"],
                    [
                      "PAN",
                      auditor.terms.pan ? (
                        <Masked key="pan" value={auditor.terms.pan} label={`the PAN of ${auditor.fullName}`} canReveal={can.revealPan} onReveal={reveal("pan")} />
                      ) : auditor.terms.panOnFile ? (
                        "On file. Operations and Finance can see it."
                      ) : (
                        "Not on file"
                      ),
                    ],
                    [
                      "ID document",
                      auditor.terms.idFileName ? (
                        can.openIdDocument ? (
                          <button key="id" type="button" className="lk" onClick={() => setDialog({ kind: "idDocument" })}>
                            {auditor.terms.idFileName}
                          </button>
                        ) : (
                          "On file"
                        )
                      ) : (
                        "Not on file"
                      ),
                    ],
                  ]}
                />
              </Panel>
            </div>
            <div className="c6">
              <Panel title="Bank details">
                {auditor.bank ? (
                  <DescriptionList
                    one
                    items={[
                      ["Bank", auditor.bank.bankName],
                      [
                        "Account number",
                        <Masked key="account" value={auditor.bank.accountNumber} label={`the account number of ${auditor.fullName}`} canReveal={can.revealAccount} onReveal={reveal("account")} />,
                      ],
                      ["IFSC", <span key="ifsc" className="num">{auditor.bank.ifsc}</span>],
                    ]}
                  />
                ) : (
                  <p className="muted">{auditor.maySeeBank ? "No bank details on file." : "Operations and Finance can see bank details."}</p>
                )}
              </Panel>
            </div>
          </div>
        ) : null}
      </div>

      {dialog?.kind === "end" ? <EndEngagement auditor={auditor} onClose={close} /> : null}
      {dialog?.kind === "qualification" ? <QualificationForm auditor={auditor} qualification={dialog.qualification} options={options} onClose={close} onSaved={saved} /> : null}
      {dialog?.kind === "removeQualification" ? <RemoveQualification auditor={auditor} qualification={dialog.qualification} onClose={close} /> : null}
      {dialog?.kind === "dates" ? <DatesForm auditor={auditor} kind={dialog.dates} options={options} onClose={close} onSaved={saved} /> : null}
      {dialog?.kind === "removeDates" ? (
        <ConfirmBox
          title={dialog.period.kind === "Leave" ? "Remove this leave?" : "Remove these days?"}
          description={`${days(dialog.period)}${dialog.period.kind === "Leave" ? `, ${dialog.period.label}` : ""}`}
          confirmLabel="Remove"
          danger
          onClose={close}
          onConfirm={async () => report(await removeDates(auditor.id, dialog.period.id))}
        />
      ) : null}
      {dialog?.kind === "step" ? (
        <ConfirmBox
          title={`${dialog.label}?`}
          description={`This records the step as complete for ${auditor.fullName}. When all four steps are done, offers can be sent.`}
          confirmLabel="Mark as done"
          onClose={close}
          onConfirm={async () => report(await completeStep(auditor.id, dialog.step))}
        />
      ) : null}
      {dialog?.kind === "idDocument" && auditor.terms?.idFileName ? (
        <ConfirmBox
          title="Open the ID document"
          description="Identity documents are personal data. The reason is recorded in the audit log."
          reasonLabel="Reason for opening"
          confirmLabel="Open document"
          onClose={close}
          onConfirm={async (reason) => {
            const name = auditor.terms?.idFileName ?? "id-document";
            const message = await downloadFile(
              `/auditors/${auditor.id}/id-document`,
              { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ reason }) },
              name,
            );
            toast(message ?? `${name} downloaded`, Boolean(message));
          }}
        />
      ) : null}
    </>
  );
}
