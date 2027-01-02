namespace Crm.Portals.Contracts;

/// <param name="IsLive">False while the scheme is still a draft.</param>
public sealed record SchemeSummary(string Code, string Name, string PortalName, string FacilityIdLabel, bool IsLive);

/// <summary>The audit schemes on offer, for modules that refer to a scheme by its code.</summary>
public interface ISchemeDirectory
{
    Task<IReadOnlyList<SchemeSummary>> ListAsync(CancellationToken cancellationToken);
}
