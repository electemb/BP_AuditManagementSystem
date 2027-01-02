namespace Crm.Portals.Contracts;

/// <param name="ReviewRequired">An internal review comes before portal submission.</param>
/// <param name="Stages">The steps on the portal, in order. The last one is the published report.</param>
/// <param name="LateAfterDays">Days without an update after which an audit counts as late.</param>
/// <param name="StoresReport">A copy of the portal report may be kept.</param>
/// <param name="IsLive">False while the scheme is still a draft.</param>
public sealed record SchemeSummary(
    string Code,
    string Name,
    string PortalName,
    string PortalUrl,
    string FacilityIdLabel,
    bool ReviewRequired,
    IReadOnlyList<string> Stages,
    int LateAfterDays,
    bool StoresReport,
    bool IsLive);

/// <summary>The audit schemes on offer, for modules that refer to a scheme by its code.</summary>
public interface ISchemeDirectory
{
    Task<IReadOnlyList<SchemeSummary>> ListAsync(CancellationToken cancellationToken);
}
