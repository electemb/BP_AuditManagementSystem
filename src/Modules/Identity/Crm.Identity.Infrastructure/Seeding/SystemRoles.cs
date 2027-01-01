using Crm.Identity.Domain.Users;
using Crm.SharedKernel.Security;
using static Crm.Identity.Contracts.Permissions;
using RoleNames = Crm.Identity.Contracts.RoleNames;

namespace Crm.Identity.Infrastructure.Seeding;

internal sealed record RoleSeed(
    string Name, string Description, UserType AssignableTo, bool RequiresMfa, IReadOnlyList<PermissionGrant> Grants);

internal sealed record PermissionGrant(string Permission, PermissionScope Scope);

/// <summary>
/// The starting permission matrix, taken from SRS section 2.4, and the roles that must use
/// two-factor authentication, from NFR-SEC-02. Where the approved prototype gives a role more
/// than the SRS does (an administrator may create, edit and delete leads and clients), the
/// prototype is followed. It is applied only when a role is first
/// created; after that the database is the source of truth.
/// </summary>
internal static class SystemRoles
{
    public static readonly IReadOnlyList<RoleSeed> All =
    [
        new(RoleNames.Admin, "Users, roles, schemes, settings and data-protection requests.", UserType.Employee, true,
            Grants(PermissionScope.All,
                Leads.Read, Leads.Create, Leads.Update, Leads.Delete,
                Enrollment.Read, Enrollment.Create, Enrollment.Update, Enrollment.Delete, Enrollment.ViewUnmasked,
                Research.Read,
                Quotation.Read, Quotation.ApproveDiscount,
                Billing.Read, Billing.ReadMargin,
                AuditorPool.Read, AuditorPool.Update,
                Scheduling.Read,
                Offers.Read,
                Visits.Read, Expenses.Read,
                Portal.Read, Review.Read, Release.Read,
                Payables.Read,
                Schemes.Read, Schemes.Manage,
                Administration.ReadUsers, Administration.ManageUsers,
                Administration.ReadRoles, Administration.ManageRoles,
                Administration.ReadSettings, Administration.ManageSettings,
                Administration.ManageDataRequests,
                AuditLog.Read)),

        new(RoleNames.Sales, "Leads, enrollment, client communication, quotations and agreements.", UserType.Employee, false,
            [
                .. Grants(PermissionScope.All,
                    Leads.Read, Leads.Create, Leads.Update, Leads.Delete,
                    Enrollment.Read, Enrollment.Create, Enrollment.Update, Enrollment.Delete,
                    Research.ReadResult,
                    Quotation.Read, Quotation.Create, Quotation.Update, Quotation.Delete,
                    Billing.Read,
                    Scheduling.Read,
                    Portal.Read, Release.Read),
                .. Grants(PermissionScope.Own, Enrollment.ViewUnmasked),
            ]),

        new(RoleNames.Operations, "Client research, auditor pool, allocation, scheduling and tracking.", UserType.Employee, true,
            Grants(PermissionScope.All,
                Leads.Read,
                Enrollment.Read, Enrollment.VerifyKyc,
                Research.Read, Research.Create, Research.Update,
                Quotation.Read,
                Billing.Read,
                AuditorPool.Read, AuditorPool.Create, AuditorPool.Update, AuditorPool.ReadKyc,
                Scheduling.Read, Scheduling.Create, Scheduling.Update,
                Scheduling.ReadSemiAnnouncedDate, Scheduling.ReadUnannouncedDate,
                Offers.Read, Offers.Create, Offers.Update,
                Visits.Read, Visits.Update, Visits.Approve,
                Expenses.Read, Expenses.Approve,
                Portal.Read, Portal.Create, Portal.Update,
                Review.Read,
                Release.Read, Release.Create, Release.Update,
                Payables.Read, Payables.Approve,
                Schemes.Read)),

        new(RoleNames.Finance, "Proforma, payments, tax invoices, refunds and auditor payables.", UserType.Employee, true,
            Grants(PermissionScope.All,
                Enrollment.Read,
                Quotation.Read,
                Billing.Read, Billing.Create, Billing.Update, Billing.ReadMargin,
                AuditorPool.Read, AuditorPool.ReadBankDetails,
                Expenses.Read,
                Payables.Read, Payables.Create, Payables.Update)),

        new(RoleNames.Reviewer, "Internal review and approval of high-risk research.", UserType.Employee, true,
            Grants(PermissionScope.All,
                Enrollment.Read,
                Research.Read, Research.Approve,
                AuditorPool.Read,
                Scheduling.Read, Scheduling.ReadSemiAnnouncedDate,
                Visits.Read,
                Portal.Read,
                Review.Read, Review.Approve,
                Release.Read,
                Schemes.Read,
                AuditLog.Read)),

        new(RoleNames.InternalAuditor, "An employed auditor: own offers, visits, portal updates and expenses.", UserType.Employee, false,
            Grants(PermissionScope.Own, [Research.Read, .. AuditorWork])),

        new(RoleNames.ExternalAuditor, "A freelance or firm-supplied auditor: own audits, terms, documents and fees.", UserType.Auditor, true,
            Grants(PermissionScope.Own, AuditorWork)),

        new(RoleNames.Customer, "A person at a client company. Reserved for the customer app and website.", UserType.Customer, false,
            []),
    ];

    /// <summary>What every auditor may do, always limited to their own records.</summary>
    private static string[] AuditorWork =>
    [
        AuditorPool.Read, AuditorPool.Update,
        Scheduling.Read, Scheduling.ReadSemiAnnouncedDate, Scheduling.ReadUnannouncedDate,
        Offers.Read, Offers.Respond,
        Visits.Read, Visits.Create, Visits.Update,
        Expenses.Read, Expenses.Create, Expenses.Update,
        Portal.Read, Portal.Update,
        Review.Read,
        Release.Read,
        Payables.Read,
    ];

    private static PermissionGrant[] Grants(PermissionScope scope, params string[] permissions) =>
        [.. permissions.Select(p => new PermissionGrant(p, scope))];
}
