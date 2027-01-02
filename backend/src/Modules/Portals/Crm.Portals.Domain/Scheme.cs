namespace Crm.Portals.Domain;

public enum SchemeStatus
{
    /// <summary>Being set up. Not offered on new leads or enrollments.</summary>
    Draft = 1,
    Live = 2,
}

/// <summary>How audits of a scheme are followed on its portal.</summary>
public sealed record SchemeTracking(bool ReviewRequired, IReadOnlyList<string> Stages, int LateAfterDays, bool StoresReport);

/// <summary>
/// An audit scheme and the third-party portal its audits are tracked on, for example
/// Sedex SMETA on the Sedex portal. Each facility has one ID on each portal.
/// </summary>
public sealed class Scheme
{
    public const int CodeMaxLength = 20;
    public const int NameMaxLength = 100;

    private Scheme()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Short, stable key other modules store, such as SMETA.</summary>
    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string PortalName { get; private set; } = string.Empty;

    public string PortalUrl { get; private set; } = string.Empty;

    /// <summary>What the portal calls a facility's ID, for example "Sedex site reference".</summary>
    public string FacilityIdLabel { get; private set; } = string.Empty;

    /// <summary>An internal review comes before portal submission (SRS FR-PRT-01).</summary>
    public bool ReviewRequired { get; private set; }

    /// <summary>The steps an audit goes through on the portal, in order. The last one is the published report.</summary>
    public List<string> Stages { get; private set; } = [];

    /// <summary>An audit counts as late when its stage has not been updated for more than this many days (SRS FR-PRT-03).</summary>
    public int LateAfterDays { get; private set; }

    /// <summary>The terms of the scheme allow a copy of the portal report to be kept here (SRS FR-PRT-04).</summary>
    public bool StoresReport { get; private set; }

    public SchemeStatus Status { get; private set; }

    public int SortOrder { get; private set; }

    public static Scheme Create(
        string code, string name, string portalName, string portalUrl, string facilityIdLabel, SchemeTracking tracking, SchemeStatus status, int sortOrder) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            PortalName = portalName.Trim(),
            PortalUrl = portalUrl.Trim(),
            FacilityIdLabel = facilityIdLabel.Trim(),
            ReviewRequired = tracking.ReviewRequired,
            Stages = [.. tracking.Stages],
            LateAfterDays = tracking.LateAfterDays,
            StoresReport = tracking.StoresReport,
            Status = status,
            SortOrder = sortOrder,
        };
}
