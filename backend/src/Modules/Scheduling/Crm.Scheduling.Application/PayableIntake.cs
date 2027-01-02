using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Domain;

namespace Crm.Scheduling.Application;

/// <summary>
/// Raises what is owed for each audit whose fieldwork is done. Like <see cref="AuditIntake"/>, it is
/// safe to run on every read, and by two people at once.
/// </summary>
public sealed class PayableIntake(
    IAuditRepository audits,
    IOfferRepository offers,
    IVisitRepository visits,
    IPayableRepository payables,
    ISchedulingUnitOfWork unitOfWork,
    SchedulingAccess access)
{
    public const string PayableSeries = "PY";

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        var known = await payables.ListAuditIdsAsync(cancellationToken);
        var fresh = (await audits.ListAsync(null, cancellationToken)).Where(a => a.IsAfterFieldwork && a.AuditorId is not null && !known.Contains(a.Id)).ToList();
        if (fresh.Count == 0)
        {
            return;
        }

        var left = (await visits.ListAsync(cancellationToken)).ToDictionary(v => v.AuditId, v => v.CheckOutAt ?? v.CheckInAt);
        var fees = (await offers.ListAsync(cancellationToken))
            .Where(o => o.Status == OfferStatus.Accepted)
            .GroupBy(o => (o.AuditId, o.AuditorId))
            .ToDictionary(g => g.Key, g => g.MaxBy(o => o.CreatedAt)!.Fee);
        foreach (var found in fresh.Where(a => left.ContainsKey(a.Id)).OrderBy(a => left[a.Id]))
        {
            payables.Add(Payable.Raise(
                Payable.NumberFor(await audits.NextNumberAsync(PayableSeries, 0, cancellationToken)),
                found.Id,
                found.AuditorId!.Value,
                fees.GetValueOrDefault((found.Id, found.AuditorId.Value)),
                DateOnly.FromDateTime(left[found.Id].ToOffset(SchedulingAccess.BusinessOffset).DateTime),
                access.Now));
        }

        // Someone else raising the same ones a moment earlier is fine: theirs are kept.
        await unitOfWork.TrySaveNewAsync(cancellationToken);
    }
}
