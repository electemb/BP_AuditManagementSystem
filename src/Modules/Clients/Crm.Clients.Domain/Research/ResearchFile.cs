using Crm.Clients.Domain.Companies;

namespace Crm.Clients.Domain.Research;

/// <summary>The six checks made on every client before a quotation (SRS FR-RES-01).</summary>
public enum ResearchCategory
{
    LitigationSearch = 0,
    PollutionBoardNotices = 1,
    MediaAndNgoReports = 2,
    PreviousAuditResults = 3,
    SanctionsAndBlacklist = 4,
    AuditorConflicts = 5,
}

public enum Severity
{
    None = 0,
    Low = 1,
    Medium = 2,
    High = 3,
}

public enum ResearchStatus
{
    /// <summary>Operations is still working on the checks.</summary>
    Open = 0,

    /// <summary>A high finding was recorded, so a Reviewer must approve the decision.</summary>
    AwaitingApproval = 1,
    Decided = 2,
}

public enum ResearchDecision
{
    Go = 0,
    GoWithConditions = 1,
    NoGo = 2,
}

/// <summary>What a decision call did to the file.</summary>
public enum DecisionOutcome
{
    Refused = 0,
    SentForApproval = 1,
    Final = 2,
}

/// <summary>What was found on one check (SRS FR-RES-02).</summary>
public sealed record CheckDetails(string Source, DateOnly CheckedOn, string Finding, Severity Severity);

public sealed record CheckFile(Guid FileId, string FileName);

/// <summary>
/// The research on one enrollment: six checks, a risk rating worked out from them, and a
/// Go / No-go decision (SRS FR-RES-01 to 04). A high finding sends the decision to a Reviewer.
/// </summary>
public sealed class ResearchFile
{
    public const int NumberMaxLength = 20;
    public const int SourceMaxLength = 500;
    public const int TextMaxLength = 2000;
    public const int ReasonMaxLength = 500;

    /// <summary>Research older than this must be redone before a new audit (SRS FR-RES-05).</summary>
    public const int ValidForMonths = 12;

    private readonly List<ResearchCheck> _checks = [];

    private ResearchFile()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>For people: RS-2027-0031, the enrollment's own number.</summary>
    public string Number { get; private set; } = string.Empty;

    public Guid EnrollmentId { get; private set; }

    public Guid CompanyId { get; private set; }

    public ResearchStatus Status { get; private set; }

    /// <summary>The decision made, or the one proposed while a Reviewer's approval is awaited.</summary>
    public ResearchDecision? Decision { get; private set; }

    public string? Conditions { get; private set; }

    /// <summary>Why the answer is No-go.</summary>
    public string? Reason { get; private set; }

    public Guid? RecordedBy { get; private set; }

    public Guid? ApprovedBy { get; private set; }

    public DateOnly? DecidedOn { get; private set; }

    /// <summary>What the Reviewer asked for when the file was last sent back.</summary>
    public string? ReturnReason { get; private set; }

    public Guid StartedBy { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<ResearchCheck> Checks => _checks;

    public int ChecksDone => _checks.Count(c => c.IsDone);

    public bool AllChecksDone => _checks.TrueForAll(c => c.IsDone);

    /// <summary>Set by the most serious finding. Pending until every check is done, unless one is already Medium or High.</summary>
    public RiskLevel Risk
    {
        get
        {
            if (_checks.Exists(c => c.Severity == Severity.High))
            {
                return RiskLevel.High;
            }

            if (_checks.Exists(c => c.Severity == Severity.Medium))
            {
                return RiskLevel.Medium;
            }

            return AllChecksDone ? RiskLevel.Low : RiskLevel.Pending;
        }
    }

    public static ResearchFile Start(string enrollmentNumber, Guid enrollmentId, Guid companyId, Guid startedBy, DateTimeOffset now)
    {
        var file = new ResearchFile
        {
            Id = Guid.CreateVersion7(now),
            Number = NumberFor(enrollmentNumber),
            EnrollmentId = enrollmentId,
            CompanyId = companyId,
            Status = ResearchStatus.Open,
            StartedBy = startedBy,
            StartedAt = now,
            UpdatedAt = now,
        };
        file._checks.AddRange(Enum.GetValues<ResearchCategory>().Select(category => new ResearchCheck(file.Id, category, now)));
        return file;
    }

    /// <summary>ENR-2027-0031 gives RS-2027-0031.</summary>
    public static string NumberFor(string enrollmentNumber)
    {
        var dash = enrollmentNumber.IndexOf('-', StringComparison.Ordinal);
        return "RS" + (dash < 0 ? "-" + enrollmentNumber : enrollmentNumber[dash..]);
    }

    public bool IsOlderThanAllowed(DateOnly today) => DecidedOn is { } decided && decided.AddMonths(ValidForMonths) < today;

    public ResearchCheck CheckFor(ResearchCategory category) => _checks.Single(c => c.Category == category);

    /// <returns>False when the file is no longer open.</returns>
    public bool RecordCheck(ResearchCategory category, CheckDetails details, CheckFile? file, Guid by, DateTimeOffset now)
    {
        if (Status != ResearchStatus.Open)
        {
            return false;
        }

        CheckFor(category).Record(details, file, by, now);
        UpdatedAt = now;
        return true;
    }

    /// <summary>
    /// Operations records the decision. With a high finding it only becomes a proposal
    /// for the Reviewer (SRS FR-RES-03).
    /// </summary>
    public DecisionOutcome Decide(ResearchDecision decision, string? conditions, string? reason, Guid by, DateOnly today, DateTimeOffset now)
    {
        if (Status != ResearchStatus.Open || !AllChecksDone)
        {
            return DecisionOutcome.Refused;
        }

        Apply(decision, conditions, reason, now);
        RecordedBy = by;
        ReturnReason = null;
        if (Risk == RiskLevel.High)
        {
            Status = ResearchStatus.AwaitingApproval;
            return DecisionOutcome.SentForApproval;
        }

        Close(today);
        return DecisionOutcome.Final;
    }

    /// <summary>The Reviewer's decision on a file with a high finding. It may differ from the proposal.</summary>
    public DecisionOutcome Approve(ResearchDecision decision, string? conditions, string? reason, Guid by, DateOnly today, DateTimeOffset now)
    {
        if (Status != ResearchStatus.AwaitingApproval)
        {
            return DecisionOutcome.Refused;
        }

        Apply(decision, conditions, reason, now);
        ApprovedBy = by;
        Close(today);
        return DecisionOutcome.Final;
    }

    /// <summary>The Reviewer sends the file back so the checks can be updated.</summary>
    public bool Return(string reason, DateTimeOffset now)
    {
        if (Status != ResearchStatus.AwaitingApproval)
        {
            return false;
        }

        Status = ResearchStatus.Open;
        Decision = null;
        Conditions = null;
        Reason = null;
        ReturnReason = reason.Trim();
        UpdatedAt = now;
        return true;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void Apply(ResearchDecision decision, string? conditions, string? reason, DateTimeOffset now)
    {
        Decision = decision;
        Conditions = decision == ResearchDecision.GoWithConditions ? Clean(conditions) : null;
        Reason = decision == ResearchDecision.NoGo ? Clean(reason) : null;
        UpdatedAt = now;
    }

    private void Close(DateOnly today)
    {
        Status = ResearchStatus.Decided;
        DecidedOn = today;
    }
}

/// <summary>One of the six checks. Empty until someone records what they found.</summary>
public sealed class ResearchCheck
{
    private ResearchCheck()
    {
    }

    internal ResearchCheck(Guid researchFileId, ResearchCategory category, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        ResearchFileId = researchFileId;
        Category = category;
    }

    public Guid Id { get; private set; }

    public Guid ResearchFileId { get; private set; }

    public ResearchCategory Category { get; private set; }

    /// <summary>A web address or the name of a document.</summary>
    public string? Source { get; private set; }

    public DateOnly? CheckedOn { get; private set; }

    public string? Finding { get; private set; }

    public Severity? Severity { get; private set; }

    public Guid? CheckedBy { get; private set; }

    /// <summary>An optional supporting document.</summary>
    public Guid? FileId { get; private set; }

    public string? FileName { get; private set; }

    public DateTimeOffset? RecordedAt { get; private set; }

    public bool IsDone => Severity is not null;

    internal void Record(CheckDetails details, CheckFile? file, Guid by, DateTimeOffset now)
    {
        Source = details.Source.Trim();
        CheckedOn = details.CheckedOn;
        Finding = details.Finding.Trim();
        Severity = details.Severity;
        CheckedBy = by;
        RecordedAt = now;
        if (file is not null)
        {
            FileId = file.FileId;
            FileName = file.FileName;
        }
    }
}
