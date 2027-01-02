using Crm.Clients.Contracts;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;

namespace Crm.Scheduling.Application;

/// <summary>Shared mapping for visits and expenses.</summary>
public sealed class VisitReader(SchedulingReader reader)
{
    public const string Pending = "Pending";

    /// <summary>An auditor sees the exact day of their own audit, whatever the client is told.</summary>
    public static readonly SchedulingRights OwnAudit = new(true, false, true, true, false, false);

    public async Task<int> RadiusAsync(CancellationToken cancellationToken) =>
        (await reader.SettingsAsync(cancellationToken)).CheckInRadiusMetres;

    /// <summary>How the arrival was recorded: Manual, Outside, Within or NoPin. Pending when there is none.</summary>
    public static string StateOf(Visit? visit, int radiusMetres) => visit switch
    {
        null => Pending,
        { Manual: true } => "Manual",
        { DistanceMetres: null } => "NoPin",
        _ => visit.IsOutside(radiusMetres) ? "Outside" : "Within",
    };

    /// <summary>The phone's position with its distance from the facility pin.</summary>
    public static VisitPosition Measure(AuditSite? site, PositionRequest request)
    {
        var point = new GeoPoint(request.Latitude!.Value, request.Longitude!.Value);
        return new VisitPosition(
            point, site is { Latitude: { } latitude, Longitude: { } longitude } ? new GeoPoint(latitude, longitude).MetresTo(point) : null);
    }

    public static ExpenseLine ToLine(Expense expense, Audit audit, AuditNames names) => new(
        expense.Id, expense.Number, audit.Id, audit.Number, names.Company(audit), names.Facility(audit),
        expense.AuditorId, names.Auditor(expense.AuditorId).Name, expense.Type.ToString(), expense.From, expense.To, expense.Kilometres,
        expense.SpentOn, expense.Amount, Expense.Currency, expense.Description, expense.ReceiptFileName, expense.Status.ToString(), expense.Reason);
}
