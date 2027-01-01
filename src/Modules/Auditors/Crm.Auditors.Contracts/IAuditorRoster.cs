namespace Crm.Auditors.Contracts;

public sealed record RosterQualification(string SchemeCode, DateOnly ValidFrom, DateOnly ValidTo);

/// <param name="Label">The type of leave. Empty for declared availability.</param>
public sealed record RosterPeriod(DateOnly From, DateOnly To, string Label);

public sealed record RosterConflict(Guid CompanyId, string Reason);

/// <summary>An auditor as allocation sees them: everything the eligibility rules and the ranking need.</summary>
/// <param name="Active">Onboarding is complete and the engagement has not ended.</param>
/// <param name="StatusNote">Why the auditor is not active, for example "Onboarding incomplete". Empty when active.</param>
/// <param name="PerAudit">The rate is for the whole audit, not for a day.</param>
public sealed record RosterAuditor(
    Guid Id,
    string FullName,
    bool External,
    string? FirmName,
    string BaseCity,
    double Latitude,
    double Longitude,
    IReadOnlyList<string> Languages,
    bool Active,
    string StatusNote,
    bool PerAudit,
    decimal Rate,
    IReadOnlyList<RosterQualification> Qualifications,
    IReadOnlyList<RosterPeriod> Leave,
    IReadOnlyList<RosterPeriod> Available,
    IReadOnlyList<RosterConflict> Conflicts);

/// <summary>How to reach an auditor, in full. Only for sending them a message.</summary>
public sealed record AuditorContact(string FullName, string Phone, string Email);

/// <summary>The auditor pool, for the module that allocates audits.</summary>
public interface IAuditorRoster
{
    /// <summary>Everyone whose engagement has not ended, by name.</summary>
    Task<IReadOnlyList<RosterAuditor>> ListAsync(CancellationToken cancellationToken);

    /// <summary>One auditor, whatever their status. Null when there is none.</summary>
    Task<RosterAuditor?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Names and engagement types for the given ids, ended auditors included.</summary>
    Task<IReadOnlyDictionary<Guid, (string Name, bool External)>> GetNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task<AuditorContact?> GetContactAsync(Guid id, CancellationToken cancellationToken);
}
