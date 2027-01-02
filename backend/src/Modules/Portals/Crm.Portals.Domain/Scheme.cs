namespace Crm.Portals.Domain;

public enum SchemeStatus
{
    /// <summary>Being set up. Not offered on new leads or enrollments.</summary>
    Draft = 1,
    Live = 2,
}

/// <summary>How serious a finding can be, and the days a facility has to correct it unless the portal says otherwise (SRS FR-CAP-03).</summary>
public sealed record SchemeSeverity(string Name, int Days);

/// <summary>What a scheme and its portal are called, and who may audit it.</summary>
/// <param name="Qualification">What an auditor must hold, in words.</param>
public sealed record SchemeProfile(string Name, string PortalName, string PortalUrl, string FacilityIdLabel, string Qualification);

/// <summary>How audits of a scheme are followed on its portal.</summary>
/// <param name="Severities">The most serious first.</param>
public sealed record SchemeTracking(
    bool ReviewRequired, IReadOnlyList<string> Stages, int LateAfterDays, bool StoresReport, IReadOnlyList<SchemeSeverity> Severities);

/// <summary>
/// An audit scheme and the third-party portal its audits are tracked on, for example
/// Sedex SMETA on the Sedex portal. Each facility has one ID on each portal.
/// </summary>
public sealed class Scheme
{
    public const int CodeMaxLength = 20;
    public const int NameMaxLength = 100;
    public const int UrlMaxLength = 300;
    public const int QualificationMaxLength = 200;

    /// <summary>As long as the findings and the stages of an audit can keep.</summary>
    public const int SeverityMaxLength = 40;
    public const int StageMaxLength = 100;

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

    /// <summary>What an auditor must hold to audit this scheme, in words.</summary>
    public string Qualification { get; private set; } = string.Empty;

    /// <summary>An internal review comes before portal submission (SRS FR-PRT-01).</summary>
    public bool ReviewRequired { get; private set; }

    /// <summary>The steps an audit goes through on the portal, in order. The last one is the published report.</summary>
    public List<string> Stages { get; private set; } = [];

    /// <summary>An audit counts as late when its stage has not been updated for more than this many days (SRS FR-PRT-03).</summary>
    public int LateAfterDays { get; private set; }

    /// <summary>The terms of the scheme allow a copy of the portal report to be kept here (SRS FR-PRT-04).</summary>
    public bool StoresReport { get; private set; }

    public List<SchemeSeverity> Severities { get; private set; } = [];

    public SchemeStatus Status { get; private set; }

    public int SortOrder { get; private set; }

    public static Scheme Create(string code, SchemeProfile profile, SchemeTracking tracking, SchemeStatus status, int sortOrder)
    {
        var scheme = new Scheme { Id = Guid.CreateVersion7(), Code = code.Trim().ToUpperInvariant(), SortOrder = sortOrder };
        scheme.Change(profile, tracking, status);
        return scheme;
    }

    public void Change(SchemeProfile profile, SchemeTracking tracking, SchemeStatus status)
    {
        Name = profile.Name.Trim();
        PortalName = profile.PortalName.Trim();
        PortalUrl = profile.PortalUrl.Trim();
        FacilityIdLabel = profile.FacilityIdLabel.Trim();
        Qualification = profile.Qualification.Trim();
        ReviewRequired = tracking.ReviewRequired;
        Stages = [.. tracking.Stages];
        LateAfterDays = tracking.LateAfterDays;
        StoresReport = tracking.StoresReport;
        Severities = [.. tracking.Severities];
        Status = status;
    }

    /// <summary>A short key made from the name, with a number behind it when another scheme has the same one.</summary>
    public static string CodeFor(string name, IReadOnlyCollection<string> taken)
    {
        var letters = new string([.. name.Where(char.IsAsciiLetterOrDigit).Take(8)]).ToUpperInvariant();
        var start = letters.Length == 0 ? "SCHEME" : letters;
        var code = start;
        for (var next = 2; taken.Contains(code); next++)
        {
            code = $"{start}{next}";
        }

        return code;
    }

    public static bool IsWebAddress(string? value) =>
        Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && uri.UserInfo.Length == 0;
}
