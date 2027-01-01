namespace Crm.Identity.Contracts;

/// <summary>
/// Every permission an endpoint can ask for, grouped by the modules of SRS section 2.4.
/// Which role holds which permission is data (see the role seed), not code.
/// </summary>
public static class Permissions
{
    public static class Leads
    {
        public const string Read = "leads.read";
        public const string Create = "leads.create";
        public const string Update = "leads.update";
        public const string Delete = "leads.delete";
    }

    public static class Enrollment
    {
        public const string Read = "enrollment.read";
        public const string Create = "enrollment.create";
        public const string Update = "enrollment.update";
        public const string Delete = "enrollment.delete";

        /// <summary>See KYC documents and personal data unmasked, with a logged reason.</summary>
        public const string ViewUnmasked = "enrollment.pii.unmask";

        /// <summary>Open a company's KYC documents and mark them as verified.</summary>
        public const string VerifyKyc = "enrollment.kyc.verify";
    }

    public static class Research
    {
        public const string Read = "research.read";

        /// <summary>See only the Go / No-go result, not the findings.</summary>
        public const string ReadResult = "research.result.read";
        public const string Create = "research.create";
        public const string Update = "research.update";
        public const string Approve = "research.approve";
    }

    public static class Quotation
    {
        public const string Read = "quotation.read";
        public const string Create = "quotation.create";
        public const string Update = "quotation.update";
        public const string Delete = "quotation.delete";

        /// <summary>Approve a discount above the limit in the organisation settings (FR-QT-03).</summary>
        public const string ApproveDiscount = "quotation.discount.approve";
    }

    public static class Billing
    {
        public const string Read = "billing.read";
        public const string Create = "billing.create";
        public const string Update = "billing.update";

        /// <summary>Margin per audit (FR-PAY-05).</summary>
        public const string ReadMargin = "billing.margin.read";
    }

    public static class AuditorPool
    {
        public const string Read = "auditor_pool.read";
        public const string Create = "auditor_pool.create";
        public const string Update = "auditor_pool.update";
        public const string ReadKyc = "auditor_pool.kyc.read";
        public const string ReadBankDetails = "auditor_pool.bank.read";
    }

    public static class Scheduling
    {
        public const string Read = "scheduling.read";
        public const string Create = "scheduling.create";
        public const string Update = "scheduling.update";

        /// <summary>The exact day of a semi-announced audit before check-in (FR-SCH-03).</summary>
        public const string ReadSemiAnnouncedDate = "scheduling.date.semi_announced.read";

        /// <summary>The exact day of an unannounced audit before check-in (FR-SCH-04).</summary>
        public const string ReadUnannouncedDate = "scheduling.date.unannounced.read";
    }

    public static class Offers
    {
        public const string Read = "offers.read";
        public const string Create = "offers.create";
        public const string Update = "offers.update";

        /// <summary>Accept or decline an offer.</summary>
        public const string Respond = "offers.respond";
    }

    public static class Visits
    {
        public const string Read = "visits.read";
        public const string Create = "visits.create";
        public const string Update = "visits.update";
        public const string Approve = "visits.approve";
    }

    public static class Expenses
    {
        public const string Read = "expenses.read";
        public const string Create = "expenses.create";
        public const string Update = "expenses.update";
        public const string Approve = "expenses.approve";
    }

    public static class Portal
    {
        public const string Read = "portal.read";
        public const string Create = "portal.create";
        public const string Update = "portal.update";
    }

    public static class Review
    {
        public const string Read = "review.read";
        public const string Approve = "review.approve";
    }

    public static class Release
    {
        public const string Read = "release.read";
        public const string Create = "release.create";
        public const string Update = "release.update";
    }

    public static class Payables
    {
        public const string Read = "payables.read";
        public const string Create = "payables.create";
        public const string Update = "payables.update";
        public const string Approve = "payables.approve";
    }

    public static class Schemes
    {
        public const string Read = "schemes.read";
        public const string Manage = "schemes.manage";
    }

    public static class Administration
    {
        public const string ReadUsers = "admin.users.read";
        public const string ManageUsers = "admin.users.manage";
        public const string ReadRoles = "admin.roles.read";
        public const string ManageRoles = "admin.roles.manage";
        public const string ReadSettings = "admin.settings.read";
        public const string ManageSettings = "admin.settings.manage";
        public const string ManageDataRequests = "admin.data_requests.manage";
    }

    public static class AuditLog
    {
        public const string Read = "audit_log.read";
    }
}

/// <summary>Names of the roles the system seeds. Administrators may add others.</summary>
public static class RoleNames
{
    public const string Admin = "Admin";
    public const string Sales = "Sales & Marketing";
    public const string Operations = "Operations";
    public const string Finance = "Finance";
    public const string Reviewer = "Reviewer";
    public const string InternalAuditor = "Internal Auditor";
    public const string ExternalAuditor = "External Auditor";
    public const string Customer = "Customer";
}
