import type { Metadata } from "next";
import { Suspense } from "react";
import { DescriptionList, Empty, NoAccess, Note, PageHead, PageSkeleton, Panel, Pill } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { getProfile, isAuditor } from "@/lib/auth";
import { formatDate, money } from "@/lib/format";
import type { PayableLine } from "@/lib/scheduling-types";

export const metadata: Metadata = { title: "My payments" };

const STATUS = { Raised: "Waiting for approval", Approved: "Approved", Paid: "Paid" } as const;

async function MyPaymentsContent() {
  if (!isAuditor(await getProfile())) {
    return <NoAccess />;
  }

  const payments = await authedApi<PayableLine[]>("/my-work/payments");
  if (!payments.ok) return <Note kind="bad">{payments.problem.detail}</Note>;

  return (
    <>
      <PageHead title="My payments" description="Fees and expenses for your audits. Payment is made by bank transfer." crumbs={[["Expenses", "/my-expenses"]]} />
      <div className="stack">
        {payments.data.length ? (
          payments.data.map((payment) => {
            const items: [string, React.ReactNode][] = [
              ["Fee", money(payment.fee)],
              ["Expenses", money(payment.expenses)],
              ["Tax deducted", money(payment.taxDeducted)],
              ["Net", <b key="net">{money(payment.net)}</b>],
            ];
            if (payment.paidOn && payment.reference) items.push(["Paid on", formatDate(payment.paidOn)], ["Reference", payment.reference]);
            return (
              <Panel
                key={payment.id}
                title={payment.facilityName}
                description={`${payment.auditNumber}, ${payment.scheme}`}
                right={<Pill>{STATUS[payment.status]}</Pill>}
              >
                <DescriptionList items={items} />
                {payment.waitingClaims ? <p className="muted small" style={{ marginTop: 12 }}>Expenses that Operations has not approved yet are not counted.</p> : null}
              </Panel>
            );
          })
        ) : (
          <Panel title="Payments" raw>
            <Empty icon="wallet" title="No payments yet" description="Your fee appears here after you check out of an audit." />
          </Panel>
        )}
      </div>
    </>
  );
}

export default function MyPaymentsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <MyPaymentsContent />
    </Suspense>
  );
}
