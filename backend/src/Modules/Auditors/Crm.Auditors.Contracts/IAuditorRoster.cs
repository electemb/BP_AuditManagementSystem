namespace Crm.Auditors.Contracts;

public sealed record RosterQualification(string SchemeCode, DateOnly ValidFrom, DateOnly ValidTo);

/// <param name="Label">The type of leave. Empty for declared availability.</param>
public sealed record RosterPeriod(DateOnly From, DateOnly To, string Label);

public sealed record RosterConflict(Guid CompanyId, string Reason);

/// <summary>An auditor as allocation sees them: everything the eligibility rules and the ranking need.</summary>
/// <param name="Active">Onboarding is complete and the engagement has not ended.</param>
/// <param name="StatusNote">Why the auditor is not active, for example "Onboarding incomplete". Empty when active.</param>
/// <param name="Employment">Full time, Freelancer or Contract, as shown to people.</param>
/// <param name="ConductVersion">The code of conduct in force.</param>
/// <param name="ConductAccepted">The auditor has accepted that version.</param>
/// <param name="PerAudit">The rate is for the whole audit, not for a day.</param>
public sealed record RosterAuditor(
    Guid Id,
    string FullName,
    bool External,
    string Employment,
    string? FirmName,
    string BaseCity,
    double Latitude,
    double Longitude,
    IReadOnlyList<string> Languages,
    string ConductVersion,
    bool ConductAccepted,
    bool Active,
    string StatusNote,
    bool PerAudit,
    decimal Rate,
    IReadOnlyList<RosterQualification> Qualifications,
    IReadOnlyList<RosterPeriod> Leave,
    IReadOnlyList<RosterPeriod> Available,
    IReadOnlyList<RosterConflict> Conflicts);

/// <summary>The auditor pool, for the module that allocates audits.</summary>
public interface IAuditorRoster
{
    /// <summary>Everyone whose engagement has not ended, by name.</summary>
    Task<IReadOnlyList<RosterAuditor>> ListAsync(CancellationToken cancellationToken);

    /// <summary>One auditor, whatever their status. Null when there is none.</summary>
    Task<RosterAuditor?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The auditor who signs in as this user. Null when the user is not an auditor.</summary>
    Task<RosterAuditor?> FindByUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Records a conflict of interest the auditor declared while answering an offer. Nothing happens when it is already on record.</summary>
    Task DeclareConflictAsync(Guid auditorId, Guid companyId, string reason, CancellationToken cancellationToken);

    /// <summary>Names and engagement types for the given ids, ended auditors included.</summary>
    Task<IReadOnlyDictionary<Guid, (string Name, bool External, string Employment)>> GetNamesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
