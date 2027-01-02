"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { Cell } from "@/components/data";
import { Grid, type GridColumn } from "@/components/grid";
import { LinkBox } from "@/components/link-box";
import { ConfirmBox, Overlay, useToast } from "@/components/overlay";
import { Button, DescriptionList, PageHead, Pill } from "@/components/ui";
import type { ConsentLine } from "@/lib/admin-types";
import { CONSENT_LABELS } from "@/lib/client-types";
import { formatDateTime } from "@/lib/format";
import { createConsentLink, withdrawConsent } from "./actions";

const status = (row: ConsentLine) => (row.withdrawnAt ? "Withdrawn" : "Granted");

const COLUMNS: GridColumn<ConsentLine>[] = [
  { key: "person", label: "Person", value: (row) => `${row.subjectName} ${row.companyName}`, render: (row) => <Cell title={row.subjectName} sub={row.companyName} /> },
  { key: "purpose", label: "Purpose", value: (row) => CONSENT_LABELS[row.purpose] },
  { key: "notice", label: "Notice", value: (row) => row.noticeVersion },
  { key: "given", label: "Given", value: (row) => row.grantedAt, render: (row) => <span className="num nw">{formatDateTime(row.grantedAt)}</span> },
  { key: "channel", label: "Channel", value: (row) => row.channel },
  { key: "ip", label: "IP address", hidden: true, value: (row) => row.ipAddress ?? "" },
  { key: "status", label: "Status", value: status, render: (row) => <Pill>{status(row)}</Pill> },
];

/** Who agreed to what, when and how (SRS FR-ENR-05, NFR-PII-01). */
export function ConsentScreen({ items }: { items: ConsentLine[] }) {
  const router = useRouter();
  const toast = useToast();
  const [viewing, setViewing] = useState<ConsentLine | null>(null);
  const [withdrawing, setWithdrawing] = useState<ConsentLine | null>(null);
  const [link, setLink] = useState<{ name: string; token: string } | null>(null);

  async function makeLink(row: ConsentLine) {
    const result = await createConsentLink(row.id);
    if (result.ok) setLink({ name: row.subjectName, token: result.data });
    else toast(result.error, true);
  }

  return (
    <>
      <PageHead title="Consent register" description="Who agreed to what, when and how. Withdrawing one purpose leaves the others in place." />
      <Grid
        name="Consent register"
        rows={items}
        rowId={(row) => row.id}
        columns={COLUMNS}
        placeholder="Search person or company"
        sort={["given", -1]}
        segments={[
          { label: "All" },
          { label: "Granted", test: (row) => !row.withdrawnAt },
          { label: "Withdrawn", test: (row) => Boolean(row.withdrawnAt) },
        ]}
        filters={[
          { key: "purpose", label: "Purpose" },
          { key: "channel", label: "Channel" },
        ]}
        onOpen={setViewing}
        actions={(row) => [
          { label: "View record", icon: "eye", onSelect: () => setViewing(row) },
          { label: "Open company", icon: "building-2", onSelect: () => router.push(`/companies/${row.companyId}`) },
          { label: "Create client link", icon: "link", onSelect: () => void makeLink(row) },
          !row.withdrawnAt && { label: "Record withdrawal", icon: "shield-off", danger: true, onSelect: () => setWithdrawing(row) },
        ]}
        empty={["user-check", "No consent recorded", "Consent is recorded when an enrollment is created."]}
      />
      {viewing ? (
        <Overlay title={CONSENT_LABELS[viewing.purpose]} description={viewing.subjectName} onClose={() => setViewing(null)} footer={<Button onClick={() => setViewing(null)}>Close</Button>}>
          <div className="bd">
            <DescriptionList
              items={[
                ["Company", viewing.companyName],
                ["Notice version", viewing.noticeVersion],
                ["Given on", formatDateTime(viewing.grantedAt)],
                ["Channel", viewing.channel],
                ["IP address", viewing.ipAddress ?? "Not recorded"],
                ["Status", <Pill key="status">{status(viewing)}</Pill>],
                ...(viewing.withdrawnAt
                  ? ([
                      ["Withdrawn on", formatDateTime(viewing.withdrawnAt)],
                      ["How the person asked", viewing.withdrawalNote],
                    ] as [string, string | null][])
                  : []),
              ]}
            />
          </div>
        </Overlay>
      ) : null}
      {withdrawing ? (
        <ConfirmBox
          danger
          title="Record that consent was withdrawn?"
          description={
            withdrawing.purpose === "AuditServices"
              ? `No new quotation can be made for this enrollment of ${withdrawing.companyName}. Work already agreed goes on.`
              : `${CONSENT_LABELS[withdrawing.purpose]} stops for ${withdrawing.subjectName}. Their other consents stay in place.`
          }
          reasonLabel="How the person asked"
          confirmLabel="Record withdrawal"
          onClose={() => setWithdrawing(null)}
          onConfirm={async (reason) => {
            const result = await withdrawConsent(withdrawing.id, reason);
            toast(result.ok ? result.message : result.error, !result.ok);
          }}
        />
      ) : null}
      {link ? (
        <LinkBox
          title={`Link for ${link.name}`}
          description="They see what they agreed to, can withdraw it, and can ask for their data. It works for 30 days."
          label="Consent link"
          url={`${window.location.origin}/client/consent/${link.token}`}
          onClose={() => setLink(null)}
        />
      ) : null}
    </>
  );
}
