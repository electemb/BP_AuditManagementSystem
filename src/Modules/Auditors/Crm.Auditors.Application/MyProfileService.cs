using Crm.Auditors.Application.Abstractions;
using Crm.Auditors.Contracts;
using Crm.Auditors.Domain;
using Crm.Identity.Contracts;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;
using ICompanyDirectory = Crm.Clients.Contracts.ICompanyDirectory;

namespace Crm.Auditors.Application;

/// <summary>
/// What a signed-in auditor sees and changes about themselves: contact details and conflicts
/// of interest. Qualifications, CV, earlier audits and dates go through the pool's own
/// services, which let auditors reach their own record.
/// </summary>
public sealed class MyProfileService(
    IAuditorRepository auditors,
    IAuditorsUnitOfWork unitOfWork,
    AuditorAccess access,
    AuditorReader reader,
    ICompanyDirectory companies,
    IAuditTrail audit)
{
    public async Task<Result<AuditorResponse>> GetAsync(CancellationToken cancellationToken) =>
        await auditors.FindByUserAsync(access.UserId, cancellationToken) is { } auditor
            ? await reader.ToResponseAsync(auditor, cancellationToken)
            : AuditorsErrors.NoAuditorRecord;

    public async Task<Result<AuditorResponse>> ChangeContactAsync(MyContactRequest request, CancellationToken cancellationToken)
    {
        var (auditor, error) = await MineAsync(cancellationToken);
        if (error is not null)
        {
            return error;
        }

        var (latitude, longitude) = AuditorLists.Cities[request.BaseCity!];
        auditor!.ChangeContact(request.Phone!, request.BaseCity!, latitude, longitude, request.Languages!);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Update", AuditorService.EntityType, auditor.FullName, auditor.Id, "Contact details changed by the auditor."), cancellationToken);
        return await reader.ToResponseAsync(auditor, cancellationToken);
    }

    public async Task<Result<AuditorResponse>> DeclareConflictAsync(MyConflictRequest request, CancellationToken cancellationToken)
    {
        var (auditor, error) = await MineAsync(cancellationToken);
        if (error is not null)
        {
            return error;
        }

        var companyId = request.CompanyId!.Value;
        if ((await companies.GetNamesAsync([companyId], cancellationToken)).Count == 0)
        {
            return AuditorsErrors.Field("auditors.conflict_company", "companyId", "Choose the company.");
        }

        if (!auditor!.DeclareConflict(companyId, request.Reason!, access.Today, access.Now))
        {
            return AuditorsErrors.Field("auditors.conflict_exists", "companyId", "You have already declared this company.");
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Update", AuditorService.EntityType, auditor.FullName, auditor.Id, "Conflict of interest declared by the auditor."), cancellationToken);
        return await reader.ToResponseAsync(auditor, cancellationToken);
    }

    /// <summary>The signed-in auditor's own record, while their engagement lasts.</summary>
    private async Task<(Auditor? Auditor, Error? Error)> MineAsync(CancellationToken cancellationToken)
    {
        var auditor = await auditors.FindByUserAsync(access.UserId, cancellationToken);
        return auditor is null || !await access.IsOwnAsync(auditor, Permissions.AuditorPool.Update, cancellationToken) ? (null, AuditorsErrors.NoAuditorRecord)
            : auditor.Status == AuditorStatus.Ended ? (null, AuditorsErrors.Ended)
            : (auditor, null);
    }
}
