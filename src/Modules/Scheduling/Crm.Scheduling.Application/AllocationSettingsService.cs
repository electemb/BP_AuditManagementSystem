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
            current.RotationMonths, current.OfferExpiryHours, current.CheckInRadiusMetres, await access.MayAsync(Permissions.Administration.ManageSettings, cancellationToken));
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

        var before = Describe(current);
        current.Change(
            request.RotationMonths, request.OfferExpiryHours, request.CheckInRadiusMetres ?? current.CheckInRadiusMetres, access.UserId, access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord(
                "Update", "Settings", "Allocation", null,
                $"Rotation period, offer expiry and check-in distance changed from {before} to {Describe(current)}."),
            cancellationToken);
        return new AllocationSettingsResponse(current.RotationMonths, current.OfferExpiryHours, current.CheckInRadiusMetres, true);
    }

    private static string Describe(AllocationSettings settings) =>
        $"{settings.RotationMonths} months, {settings.OfferExpiryHours} hours, {settings.CheckInRadiusMetres} metres";
}
