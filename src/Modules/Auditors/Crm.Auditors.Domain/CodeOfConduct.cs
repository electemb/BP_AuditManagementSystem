namespace Crm.Auditors.Domain;

public sealed record ConductSection(string Heading, string Text);

/// <summary>
/// One published version of the code of conduct. The newest is in force, and every auditor
/// must accept it before they are offered audits.
/// </summary>
public sealed class CodeOfConduct
{
    public const int VersionMaxLength = 20;
    public const int HeadingMaxLength = 120;
    public const int TextMaxLength = 4000;
    public const string FirstVersion = "1.0";

    private CodeOfConduct()
    {
    }

    public Guid Id { get; private set; }

    public string Version { get; private set; } = string.Empty;

    public DateOnly InForceFrom { get; private set; }

    /// <summary>Null for the version the system starts with.</summary>
    public Guid? PublishedBy { get; private set; }

    public DateTimeOffset PublishedAt { get; private set; }

    public List<ConductSection> Sections { get; private set; } = [];

    public static CodeOfConduct Publish(
        string version, IEnumerable<ConductSection> sections, Guid? by, DateOnly today, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        Version = version.Trim(),
        InForceFrom = today,
        PublishedBy = by,
        PublishedAt = now,
        Sections = [.. sections.Select(s => new ConductSection(s.Heading.Trim(), s.Text.Trim()))],
    };

    /// <summary>Draft wording the system starts with, for the business to replace with its approved text.</summary>
    public static IReadOnlyList<ConductSection> Draft =>
    [
        new("Independence", "Declare any family, financial or past work tie to a client before accepting an audit.\nDo not offer consultancy to a client you audit."),
        new("Gifts and payments", "Do not accept money, gifts, paid travel or hospitality beyond a simple working meal.\nReport any offer to Operations on the same day."),
        new("Honest reporting", "Record what you saw, heard and verified. Do not hide, soften or invent a finding.\nKeep evidence for every finding."),
        new("Confidentiality", "Do not share client data, photos or reports outside the audit team.\nNever tell a site the date of an unannounced or semi-announced audit."),
        new("Respect and safety", "Treat workers and managers with respect. Interview workers in private and protect their names.\nFollow the site safety rules and stop if you are at risk."),
        new("Speaking up", "Report pressure, threats or misconduct to Operations or the Admin. Nobody is penalised for an honest report."),
    ];
}
