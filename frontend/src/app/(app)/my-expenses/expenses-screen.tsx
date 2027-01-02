"use client";

import { useState } from "react";
import { useToast } from "@/components/overlay";
import { Button, Empty, LinkButton, Note, PageHead, Panel } from "@/components/ui";
import { formatDate, money, plural } from "@/lib/format";
import type { ExpenseStatus, MyExpenses } from "@/lib/scheduling-types";
import { sumOf } from "../visits/visit-model";
import { ExpenseForm, ExpenseRow } from "../visits/visit-parts";

/** The auditor's own claims: what waits for Operations, what is approved, and a form to add one. */
export function MyExpensesScreen({ claims, paidFees }: { claims: MyExpenses; paidFees: boolean }) {
  const toast = useToast();
  const [adding, setAdding] = useState(false);
  const of = (status: ExpenseStatus) => claims.items.filter((expense) => expense.status === status);
  const waiting = of("Submitted");
  const approved = of("Approved");
  const canClaim = claims.audits.length > 0;

  return (
    <>
      <PageHead
        title="Expenses"
        description="Claim travel, food and lodging after a visit."
        actions={
          <>
            {paidFees ? (
              <LinkButton href="/my-payments" icon="wallet">
                My payments
              </LinkButton>
            ) : null}
            {canClaim ? (
              <Button kind="p" icon="plus" onClick={() => setAdding(true)}>
                Add expense
              </Button>
            ) : null}
          </>
        }
      />
      <div className="kpis">
        <div className="kpi">
          <span>Waiting for approval</span>
          <b>{money(sumOf(waiting))}</b>
          <small>{plural(waiting.length, "claim")}</small>
        </div>
        <div className="kpi">
          <span>Approved</span>
          <b>{money(sumOf(approved))}</b>
          <small>{plural(approved.length, "claim")}</small>
        </div>
      </div>
      <div className="stack">
        {canClaim ? null : <Note>You can claim once you have checked in to an audit.</Note>}
        <Panel title="Your claims" raw>
          {claims.items.length ? (
            <div className="li">
              {claims.items.map((expense) => (
                <ExpenseRow key={expense.id} expense={expense} sub={`${expense.facilityName}, ${formatDate(expense.spentOn)}`} />
              ))}
            </div>
          ) : (
            <Empty icon="receipt" title="No claims yet" description="Add an expense after your visit." />
          )}
        </Panel>
      </div>
      {adding ? (
        <ExpenseForm
          audits={claims.audits}
          today={claims.today}
          onClose={() => setAdding(false)}
          onSaved={(message) => {
            setAdding(false);
            toast(message);
          }}
        />
      ) : null}
    </>
  );
}
