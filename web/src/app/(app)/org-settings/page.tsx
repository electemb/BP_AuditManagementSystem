import type { Metadata } from "next";
import { ActionForm, Field } from "@/components/form";
import { NoAccess, Note, PageHead, PageSkeleton, Panel } from "@/components/ui";
import { authedApi } from "@/lib/api";
import { PERMISSIONS, can, getProfile } from "@/lib/auth";
import { formatDateTime } from "@/lib/format";
import type { BankAccount, BusinessProfile } from "@/lib/client-types";
import type { Role, SecurityPolicy } from "@/lib/types";
import type { AllocationSettings } from "@/lib/scheduling-types";
import { AllocationSettingsPanel } from "./allocation-settings";
import { BankAccounts } from "./bank-accounts";
import { BusinessDetails } from "./business-details";
import { updateSecurityPolicy } from "./actions";
import { Suspense } from "react";

export const metadata: Metadata = { title: "Organisation settings" };

async function OrganisationSettingsContent() {
  const profile = await getProfile();
  if (!can(profile, PERMISSIONS.readSettings)) {
    return <NoAccess />;
  }

  const [policy, business, accounts, allocation, roles] = await Promise.all([
    authedApi<SecurityPolicy>("/admin/security-policy"),
    authedApi<BusinessProfile>("/business-profile"),
    authedApi<BankAccount[]>("/bank-accounts"),
    authedApi<AllocationSettings>("/allocation-settings"),
    can(profile, PERMISSIONS.readRoles) ? authedApi<Role[]>("/admin/roles") : null,
  ]);
  if (!policy.ok) {
    return <Note kind="bad">{policy.problem.detail}</Note>;
  }

  const canEdit = can(profile, PERMISSIONS.manageSettings);
  const mfaRoles = roles?.ok ? roles.data.filter((role) => role.requiresMfa).map((role) => role.name) : [];
  const fields = <PolicyFields policy={policy.data} readOnly={!canEdit} />;

  return (
    <>
      <PageHead title="Organisation settings" description="Sign-in rules for everyone, and the business details and bank accounts printed on documents." />
      <div className="cols">
        <div className="c7">
          <Panel title="Sign-in security" description={`Last changed ${formatDateTime(policy.data.updatedAt)}`}>
            {canEdit ? (
              <ActionForm action={updateSecurityPolicy} submitLabel="Save settings" wide={false} className="stack">
                <div className="fs">{fields}</div>
              </ActionForm>
            ) : (
              <div className="fs">{fields}</div>
            )}
          </Panel>
        </div>
        <div className="c5">
          <Panel title="Roles that must use two-factor sign-in">
            {mfaRoles.length ? <p>{mfaRoles.join(", ")}.</p> : <p className="muted">None.</p>}
            <p className="muted small" style={{ marginTop: 8 }}>
              Anyone else can turn it on for their own account.
            </p>
          </Panel>
        </div>
        <div className="c12">
          {business.ok ? <BusinessDetails profile={business.data} canEdit={canEdit} /> : <Note kind="bad">{business.problem.detail}</Note>}
        </div>
        <div className="c12">
          {accounts.ok ? <BankAccounts accounts={accounts.data} canEdit={canEdit} /> : <Note kind="bad">{accounts.problem.detail}</Note>}
        </div>
        <div className="c12">
          {allocation.ok ? <AllocationSettingsPanel settings={allocation.data} /> : <Note kind="bad">{allocation.problem.detail}</Note>}
        </div>
      </div>
    </>
  );
}

function PolicyFields({ policy, readOnly }: { policy: SecurityPolicy; readOnly: boolean }) {
  return (
    <>
      <Field
        name="mfaRememberDeviceDays"
        label="Remember a device for (days)"
        span={12}
        type="number"
        min={0}
        max={policy.maxRememberDeviceDays}
        step={1}
        defaultValue={policy.mfaRememberDeviceDays}
        readOnly={readOnly}
        hint={`After entering a code, a person can skip it on that device for this many days. 0 to ${policy.maxRememberDeviceDays}. Enter 0 to ask for a code at every sign-in.`}
        required
      />
      <Field
        name="sessionIdleTimeoutMinutes"
        label="Sign out after inactivity (minutes)"
        type="number"
        min={5}
        max={240}
        step={1}
        defaultValue={policy.sessionIdleTimeoutMinutes}
        readOnly={readOnly}
        hint="5 to 240"
        required
      />
      <Field
        name="sessionLifetimeHours"
        label="Longest session (hours)"
        type="number"
        min={1}
        max={24}
        step={1}
        defaultValue={policy.sessionLifetimeHours}
        readOnly={readOnly}
        hint="People sign in again after this long. 1 to 24"
        required
      />
    </>
  );
}

// The page reads the request (cookies or the link), so it streams in behind this boundary and
// navigation to it stays instant.
export default function OrganisationSettingsPage() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <OrganisationSettingsContent />
    </Suspense>
  );
}
