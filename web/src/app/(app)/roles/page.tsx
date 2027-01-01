import type { Metadata } from "next";
import { Icon, NoAccess, Note, PageHead, PageSkeleton, Panel } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile, inRoleOrder } from "@/lib/auth";
import type { Role } from "@/lib/types";
import { Suspense } from "react";

export const metadata: Metadata = { title: "Roles and permissions" };

type Op = "C" | "R" | "U" | "D" | "A";
const OPS: Op[] = ["C", "R", "U", "D", "A"];
const OP_NAMES: Record<Op, string> = { C: "Create", R: "Read", U: "Update", D: "Delete", A: "Approve" };

/** The areas of the matrix, and which permissions stand behind each letter. */
const AREAS: { name: string; note?: string; ops: Partial<Record<Op, string[]>> }[] = [
  { name: "Leads and follow-ups", ops: crud("leads") },
  { name: "Companies, enrollment and KYC", ops: crud("enrollment") },
  {
    name: "Client research",
    note: "Sales sees the result only. Internal auditors see their own audits.",
    ops: { ...crud("research"), R: ["research.read", "research.result.read"], A: ["research.approve"] },
  },
  { name: "Quotation and agreement", ops: crud("quotation") },
  { name: "Proforma, payment, invoice", ops: crud("billing") },
  { name: "Auditor pool", note: "Finance sees terms and bank details. Auditors see their own record.", ops: crud("auditor_pool") },
  {
    name: "Scheduling and allocation",
    note: "Secret dates are hidden from Admin, Sales and, for unannounced audits, the Reviewer.",
    ops: crud("scheduling"),
  },
  { name: "Offers", note: "Auditors accept or decline their own.", ops: { ...crud("offers"), A: ["offers.respond"] } },
  {
    name: "Visit and expenses",
    note: "Finance sees expenses. The Reviewer sees the visit.",
    ops: {
      C: ["visits.create", "expenses.create"],
      R: ["visits.read", "expenses.read"],
      U: ["visits.update", "expenses.update"],
      A: ["visits.approve", "expenses.approve"],
    },
  },
  { name: "Portal and findings tracking", note: "Sales sees this after release.", ops: crud("portal") },
  { name: "Internal review", ops: { R: ["review.read"], A: ["review.approve"] } },
  { name: "Report release", note: "Sales sees this after release.", ops: crud("release") },
  { name: "Auditor payables", ops: { ...crud("payables"), A: ["payables.approve"] } },
  {
    name: "Schemes, users, roles, settings",
    note: "Operations and the Reviewer can read schemes.",
    ops: {
      R: ["admin.users.read", "admin.roles.read", "admin.settings.read", "schemes.read"],
      C: ["admin.users.manage"],
      U: ["admin.users.manage", "admin.roles.manage", "admin.settings.manage", "schemes.manage"],
      D: ["admin.users.manage"],
    },
  },
  { name: "Audit log", note: "Secret dates are redacted.", ops: { R: ["audit_log.read"] } },
];

function crud(prefix: string): Partial<Record<Op, string[]>> {
  return { C: [`${prefix}.create`], R: [`${prefix}.read`], U: [`${prefix}.update`], D: [`${prefix}.delete`] };
}

const FIXED_RULES = [
  "Admin and Finance never see secret audit dates before check-in.",
  "A Reviewer cannot approve an audit they carried out.",
  "External auditors never see client pricing, research findings or other auditors.",
  "KYC documents open only with a reason, which is logged.",
];

async function RolesContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readRoles)) {
    return <NoAccess />;
  }

  const result = await authedApi<Role[]>("/admin/roles");
  if (!result.ok) {
    return <Note kind="bad">{result.problem.detail}</Note>;
  }
  const roles = { data: inRoleOrder(result.data) };

  return (
    <>
      <PageHead title="Roles and permissions" description="What each role can do. The server checks these on every request, not only on screen." />
      <Panel title="Permission matrix" raw>
        <div className="lg" style={{ padding: "12px 18px", borderBottom: "1px solid var(--line)" }}>
          {OPS.map((op) => (
            <span key={op}>
              <span className="perm">
                <i className="y">{op}</i>
              </span>
              {OP_NAMES[op]}
            </span>
          ))}
          <span>
            <span className="tag">own</span>Only records that are their own
          </span>
        </div>
        <div className="mx" tabIndex={0} aria-label="Permission matrix">
          <table>
            <thead>
              <tr>
                <th>Area</th>
                {roles.data.map((role) => (
                  <th key={role.id}>{role.name}</th>
                ))}
              </tr>
            </thead>
            <tbody>
              {AREAS.map((area) => (
                <tr key={area.name}>
                  <th scope="row">
                    {area.name}
                    {area.note ? (
                      <>
                        <br />
                        <small className="muted" style={{ fontWeight: 400 }}>
                          {area.note}
                        </small>
                      </>
                    ) : null}
                  </th>
                  {roles.data.map((role) => (
                    <td key={role.id}>
                      <Cell role={role} ops={area.ops} />
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Panel>
      <div style={{ height: 16 }} />
      <div className="cols">
        <div className="c7">
          <Panel title="Rules that no permission can change">
            <div className="stack t">
              {FIXED_RULES.map((rule) => (
                <div key={rule} className="row top">
                  <Icon name="lock" className="s" />
                  <span>{rule}</span>
                </div>
              ))}
            </div>
          </Panel>
        </div>
        <div className="c5">
          <Panel title="Two-factor sign-in">
            <dl className="dl one">
              {roles.data.map((role) => (
                <div key={role.id}>
                  <dt>{role.name}</dt>
                  <dd>{role.requiresMfa ? "Required" : "Optional"}</dd>
                </div>
              ))}
            </dl>
          </Panel>
        </div>
      </div>
    </>
  );
}

function Cell({ role, ops }: { role: Role; ops: Partial<Record<Op, string[]>> }) {
  const held = new Map(role.permissions.map((grant) => [grant.permission, grant.scope]));
  const granted = OPS.filter((op) => ops[op]?.some((permission) => held.has(permission)));
  if (granted.length === 0) {
    return <span className="muted small nw">No access</span>;
  }

  const ownOnly = granted.every((op) => ops[op]!.filter((permission) => held.has(permission)).every((permission) => held.get(permission) === "Own"));
  return (
    <span className="row" style={{ gap: 6 }}>
      <span className="perm" aria-label={granted.map((op) => OP_NAMES[op]).join(", ")}>
        {granted.map((op) => (
          <i key={op} className="y">
            {op}
          </i>
        ))}
      </span>
      {ownOnly ? <span className="tag">own</span> : null}
    </span>
  );
}

// The page reads the request (cookies or the link), so it streams in behind this boundary and
// navigation to it stays instant.
export default function RolesPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <RolesContent />
    </Suspense>
  );
}
