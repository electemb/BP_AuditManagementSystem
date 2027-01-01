using Crm.Identity.Contracts;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;

namespace Crm.Scheduling.Application;

/// <summary>The rotation period and the offer reply time, which an administrator sets.</summary>
public sealed class AllocationSettingsService(
    IAllocationSettingsRepository settings, ISchedulingUnitOfWork unitOfWork, SchedulingAccess access, IAuditTrail audit)
{
    public async Task<AllocationSettingsResponse> GetAsync(CancellationToken cancellationToken)
    {
        var current = await settings.FindAsync(cancellationToken) ?? AllocationSettings.Default();
        return new AllocationSettingsResponse(
            current.RotationMonths, current.OfferExpiryHours, await access.MayAsync(Permissions.Administration.ManageSettings, cancellationToken));
    }

    public async Task<Result<AllocationSettingsResponse>> UpdateAsync(AllocationSettingsRequest request, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.Administration.ManageSettings, cancellationToken))
        {
            return SchedulingErrors.NotAllowed;
        }

        var current = await settings.FindAsync(cancellationToken);
        if (current is null)
        {
            current = AllocationSettings.Default();
            settings.Add(current);
        }

        var before = $"{current.RotationMonths} months, {current.OfferExpiryHours} hours";
        current.Change(request.RotationMonths, request.OfferExpiryHours, access.UserId, access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord(
                "Update", "Settings", "Allocation", null,
                $"Rotation period and offer expiry changed from {before} to {request.RotationMonths} months, {request.OfferExpiryHours} hours."),
            cancellationToken);
        return new AllocationSettingsResponse(current.RotationMonths, current.OfferExpiryHours, true);
    }
}
