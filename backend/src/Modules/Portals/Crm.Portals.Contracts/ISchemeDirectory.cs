namespace Crm.Portals.Contracts;

/// <param name="ReviewRequired">An internal review comes before portal submission.</param>
/// <param name="IsLive">False while the scheme is still a draft.</param>
public sealed record SchemeSummary(string Code, string Name, string PortalName, string PortalUrl, string FacilityIdLabel, bool ReviewRequired, bool IsLive);

/// <summary>The audit schemes on offer, for modules that refer to a scheme by its code.</summary>
public interface ISchemeDirectory
{
    Task<IReadOnlyList<SchemeSummary>> ListAsync(CancellationToken cancellationToken);
}
