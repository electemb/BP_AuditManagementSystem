namespace Crm.Auditors.Domain;

public enum AuditorType
{
    /// <summary>An employee of the consultancy.</summary>
    Internal = 1,

    /// <summary>A freelancer, or someone supplied by an audit firm.</summary>
    External = 2,
}

/// <summary>How the auditor is engaged. Anyone not on the payroll is an external auditor.</summary>
public enum EmploymentType
{
    /// <summary>On our payroll.</summary>
    FullTime = 1,

    /// <summary>Works audit by audit.</summary>
    Freelancer = 2,

    /// <summary>A fixed period, direct or through an audit firm.</summary>
    Contract = 3,
}

public enum AuditorStatus
{
    /// <summary>External, with onboarding steps still open. No offers can be sent.</summary>
    Onboarding = 1,
    Active = 2,
    Ended = 3,
}

public enum FeeBasis
{
    PerDay = 1,
    PerAudit = 2,
}

/// <summary>The onboarding steps a person ticks off. Bank details count as a fourth step once they are on file.</summary>
public enum OnboardingStep
{
    Kyc = 1,
    Terms = 2,
    Nda = 3,
}

public enum QualificationStatus
{
    Valid = 1,

    /// <summary>Still valid, but ends within the alert period.</summary>
    Expiring = 2,
    Expired = 3,
}

public enum AvailabilityKind
{
    /// <summary>Days the auditor cannot work.</summary>
    Leave = 1,

    /// <summary>Days an external auditor has said they can work.</summary>
    Available = 2,
}

/// <param name="FirmId">Only for a contract auditor, and even then optional: a contract can be direct.</param>
/// <param name="ContractFrom">Only for a contract auditor.</param>
public sealed record AuditorProfile(
    string FullName,
    EmploymentType Employment,
    Guid? FirmId,
    DateOnly? ContractFrom,
    DateOnly? ContractTo,
    string BaseCity,
    double Latitude,
    double Longitude,
    string Phone,
    string Email,
    IReadOnlyList<string> Languages,
    IReadOnlyList<string> Regions);

/// <param name="Basis">Always per day for an employee, whose rate is a man-day cost.</param>
public sealed record AuditorFee(FeeBasis Basis, decimal Rate, DateOnly? ValidFrom, DateOnly? ValidTo);

/// <summary>A number stored encrypted, with enough kept in the clear to show it masked.</summary>
public sealed record ProtectedNumber(string Protected, string Tail, int Length);

public sealed record QualificationDetails(string SchemeCode, string RegistrationNumber, DateOnly ValidFrom, DateOnly ValidTo);

/// <summary>A person who can be allocated to audits: an employee, a freelancer or a contract auditor.</summary>
public sealed class Auditor
{
    public const int NameMaxLength = 200;
    public const int ShortTextMaxLength = 100;
    public const int ReasonMaxLength = 500;
    public const string Currency = "INR";

    /// <summary>A qualification ending within this many days is shown as expiring.</summary>
    public const int QualificationAlertDays = 45;

    private readonly List<Qualification> _qualifications = [];
    private readonly List<ConflictDeclaration> _conflicts = [];
    private readonly List<AvailabilityPeriod> _availability = [];
    private readonly List<CvEntry> _cv = [];
    private readonly List<PastAudit> _pastAudits = [];

    private Auditor()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>The sign-in account, once the auditor has one.</summary>
    public Guid? UserId { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public EmploymentType Employment { get; private set; }

    /// <summary>Only a contract auditor can come from a firm, and a contract can also be direct.</summary>
    public Guid? FirmId { get; private set; }

    public DateOnly? ContractFrom { get; private set; }

    public DateOnly? ContractTo { get; private set; }

    /// <summary>The version of the code of conduct the auditor last accepted.</summary>
    public string? ConductVersion { get; private set; }

    public DateTimeOffset? ConductAcceptedAt { get; private set; }

    public string BaseCity { get; private set; } = string.Empty;

    /// <summary>Where the base city is. Distance to a facility is measured from here.</summary>
    public double Latitude { get; private set; }

    public double Longitude { get; private set; }

    public string Phone { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public List<string> Languages { get; private set; } = [];

    public List<string> Regions { get; private set; } = [];

    public AuditorStatus Status { get; private set; }

    public FeeBasis FeeBasis { get; private set; }

    /// <summary>In rupees: the agreed fee of an external auditor, or the man-day cost of an employee.</summary>
    public decimal Rate { get; private set; }

    public DateOnly? RateValidFrom { get; private set; }

    public DateOnly? RateValidTo { get; private set; }

    public string? ProtectedPan { get; private set; }

    public string? PanTail { get; private set; }

    public Guid? IdFileId { get; private set; }

    public string? IdFileName { get; private set; }

    public bool KycVerified { get; private set; }

    public bool TermsSigned { get; private set; }

    public bool NdaSigned { get; private set; }

    public string? BankName { get; private set; }

    public string? Ifsc { get; private set; }

    public string? ProtectedAccountNumber { get; private set; }

    public string? AccountTail { get; private set; }

    public int AccountLength { get; private set; }

    public DateOnly JoinedOn { get; private set; }

    public DateOnly? EndedOn { get; private set; }

    public string? EndReason { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<Qualification> Qualifications => _qualifications;

    public IReadOnlyList<ConflictDeclaration> Conflicts => _conflicts;

    public IReadOnlyList<AvailabilityPeriod> Availability => _availability;

    public IReadOnlyList<CvEntry> Cv => _cv;

    /// <summary>Audits done before joining the pool.</summary>
    public IReadOnlyList<PastAudit> PastAudits => _pastAudits;

    public AuditorType Type => Employment == EmploymentType.FullTime ? AuditorType.Internal : AuditorType.External;

    public bool IsExternal => Type == AuditorType.External;

    public bool HasBank => !string.IsNullOrEmpty(BankName) && !string.IsNullOrEmpty(ProtectedAccountNumber);

    /// <summary>An employee needs no onboarding. An external auditor needs KYC, signed terms, a signed confidentiality agreement and bank details.</summary>
    public bool OnboardingComplete => !IsExternal || (KycVerified && TermsSigned && NdaSigned && HasBank);

    public static Auditor Create(AuditorProfile profile, AuditorFee fee, Guid by, DateOnly today, DateTimeOffset now)
    {
        var auditor = new Auditor { Id = Guid.CreateVersion7(now), JoinedOn = today, CreatedBy = by, CreatedAt = now };
        auditor.Update(profile, fee);
        return auditor;
    }

    /// <summary>Changes the profile and fee. Moving someone to the payroll drops what only an external auditor has.</summary>
    public void Update(AuditorProfile profile, AuditorFee fee)
    {
        FullName = profile.FullName.Trim();
        Employment = profile.Employment;
        var contract = Employment == EmploymentType.Contract;
        FirmId = contract ? profile.FirmId : null;
        ContractFrom = contract ? profile.ContractFrom : null;
        ContractTo = contract ? profile.ContractTo : null;
        BaseCity = profile.BaseCity.Trim();
        Latitude = profile.Latitude;
        Longitude = profile.Longitude;
        Phone = profile.Phone.Trim();
        Email = profile.Email.Trim().ToLowerInvariant();
        Languages = Clean(profile.Languages);
        Regions = Clean(profile.Regions);
        FeeBasis = IsExternal ? fee.Basis : FeeBasis.PerDay;
        Rate = fee.Rate;
        RateValidFrom = IsExternal ? fee.ValidFrom : null;
        RateValidTo = IsExternal ? fee.ValidTo : null;
        if (!IsExternal)
        {
            ProtectedPan = PanTail = null;
            BankName = Ifsc = ProtectedAccountNumber = AccountTail = null;
            AccountLength = 0;
            KycVerified = TermsSigned = NdaSigned = false;
        }

        RefreshStatus();
    }

    public void LinkUser(Guid userId) => UserId = userId;

    /// <summary>Whether the auditor has accepted the version of the code of conduct now in force.</summary>
    public bool HasAccepted(string currentVersion) => ConductVersion == currentVersion;

    public void AcceptConduct(string version, DateTimeOffset now)
    {
        ConductVersion = version;
        ConductAcceptedAt = now;
    }

    public void SetPan(ProtectedNumber pan)
    {
        ProtectedPan = pan.Protected;
        PanTail = pan.Tail;
    }

    public void SetIdDocument(StoredDocument document)
    {
        IdFileId = document.FileId;
        IdFileName = document.FileName;
    }

    /// <param name="account">A new account number, or null to keep the one on file.</param>
    public void SetBank(string bankName, string ifsc, ProtectedNumber? account)
    {
        BankName = bankName.Trim();
        Ifsc = ifsc.Trim().ToUpperInvariant();
        if (account is not null)
        {
            ProtectedAccountNumber = account.Protected;
            AccountTail = account.Tail;
            AccountLength = account.Length;
        }

        RefreshStatus();
    }

    public void SetOnboarding(bool kycVerified, bool termsSigned, bool ndaSigned)
    {
        if (!IsExternal)
        {
            return;
        }

        KycVerified = kycVerified;
        TermsSigned = termsSigned;
        NdaSigned = ndaSigned;
        RefreshStatus();
    }

    /// <returns>False for an employee, an ended engagement or a step already done.</returns>
    public bool CompleteStep(OnboardingStep step)
    {
        var done = step switch
        {
            OnboardingStep.Kyc => KycVerified,
            OnboardingStep.Terms => TermsSigned,
            _ => NdaSigned,
        };
        if (!IsExternal || Status == AuditorStatus.Ended || done)
        {
            return false;
        }

        SetOnboarding(KycVerified || step == OnboardingStep.Kyc, TermsSigned || step == OnboardingStep.Terms, NdaSigned || step == OnboardingStep.Nda);
        return true;
    }

    /// <summary>Stops offers to this person. Past work is kept.</summary>
    /// <returns>False when the engagement has already ended.</returns>
    public bool End(string reason, DateOnly today)
    {
        if (Status == AuditorStatus.Ended)
        {
            return false;
        }

        Status = AuditorStatus.Ended;
        EndedOn = today;
        EndReason = reason.Trim();
        return true;
    }

    /// <returns>Null when the period ends on or before the day it starts.</returns>
    public Qualification? AddQualification(QualificationDetails details, StoredDocument? proof, DateTimeOffset now)
    {
        var qualification = Qualification.Create(Id, details, proof, now);
        if (qualification is not null)
        {
            _qualifications.Add(qualification);
        }

        return qualification;
    }

    public Qualification? RemoveQualification(Guid qualificationId)
    {
        var qualification = _qualifications.SingleOrDefault(q => q.Id == qualificationId);
        if (qualification is not null)
        {
            _qualifications.Remove(qualification);
        }

        return qualification;
    }

    /// <summary>Whether the auditor holds a qualification for the scheme that covers the day.</summary>
    public bool IsQualifiedFor(string schemeCode, DateOnly day) =>
        _qualifications.Any(q => q.SchemeCode == schemeCode && q.ValidFrom <= day && day <= q.ValidTo);

    /// <summary>Replaces the declared conflicts. One that is unchanged keeps the day it was declared.</summary>
    public void SetConflicts(IReadOnlyList<(Guid CompanyId, string Reason)> conflicts, DateOnly today, DateTimeOffset now)
    {
        var kept = _conflicts.ToList();
        _conflicts.Clear();
        foreach (var (companyId, reason) in conflicts.DistinctBy(c => c.CompanyId))
        {
            var text = reason.Trim();
            var same = kept.FirstOrDefault(c => c.CompanyId == companyId && c.Reason == text);
            _conflicts.Add(same ?? ConflictDeclaration.Create(Id, companyId, text, today, now));
        }
    }

    /// <summary>Adds one conflict, as an auditor does for themselves.</summary>
    /// <returns>False when a conflict with this company is already declared.</returns>
    public bool DeclareConflict(Guid companyId, string reason, DateOnly today, DateTimeOffset now)
    {
        if (HasConflictWith(companyId))
        {
            return false;
        }

        _conflicts.Add(ConflictDeclaration.Create(Id, companyId, reason.Trim(), today, now));
        return true;
    }

    /// <summary>What an auditor may change about themselves: how to reach them and where they start from.</summary>
    public void ChangeContact(string phone, string baseCity, double latitude, double longitude, IReadOnlyList<string> languages)
    {
        Phone = phone.Trim();
        BaseCity = baseCity.Trim();
        Latitude = latitude;
        Longitude = longitude;
        Languages = Clean(languages);
    }

    public bool HasConflictWith(Guid companyId) => _conflicts.Any(c => c.CompanyId == companyId);

    /// <returns>Null when the period ends before it starts.</returns>
    public AvailabilityPeriod? AddAvailability(AvailabilityKind kind, string label, DateOnly from, DateOnly to, DateTimeOffset now)
    {
        if (to < from)
        {
            return null;
        }

        var period = AvailabilityPeriod.Create(Id, kind, label.Trim(), from, to, now);
        _availability.Add(period);
        return period;
    }

    /// <summary>Whether dates of the same kind already cover any of these days.</summary>
    public bool OverlapsAvailability(AvailabilityKind kind, DateOnly from, DateOnly to) =>
        _availability.Any(p => p.Kind == kind && p.From <= to && from <= p.To);

    public bool RemoveAvailability(Guid periodId) => _availability.RemoveAll(p => p.Id == periodId) > 0;

    public bool IsOnLeave(DateOnly day) => _availability.Any(p => p.Kind == AvailabilityKind.Leave && p.From <= day && day <= p.To);

    /// <returns>Null when the entry ends before it starts.</returns>
    public CvEntry? AddCv(CvDetails details, StoredDocument? file, DateTimeOffset now)
    {
        var entry = CvEntry.Create(Id, details, file, now);
        if (entry is not null)
        {
            _cv.Add(entry);
        }

        return entry;
    }

    public CvEntry? RemoveCv(Guid entryId)
    {
        var entry = _cv.SingleOrDefault(e => e.Id == entryId);
        if (entry is not null)
        {
            _cv.Remove(entry);
        }

        return entry;
    }

    public PastAudit AddPastAudit(PastAuditDetails details, StoredDocument? proof, DateTimeOffset now)
    {
        var past = PastAudit.Create(Id, details, proof, now);
        _pastAudits.Add(past);
        return past;
    }

    private void RefreshStatus()
    {
        if (Status != AuditorStatus.Ended)
        {
            Status = OnboardingComplete ? AuditorStatus.Active : AuditorStatus.Onboarding;
        }
    }

    private static List<string> Clean(IReadOnlyList<string> values) =>
        [.. values.Select(v => v.Trim()).Where(v => v.Length > 0).Distinct()];
}

/// <summary>Approval to audit one scheme for a period, with the certificate as proof.</summary>
public sealed class Qualification
{
    public const int RegistrationMaxLength = 60;

    private Qualification()
    {
    }

    public Guid Id { get; private set; }

    public Guid AuditorId { get; private set; }

    public string SchemeCode { get; private set; } = string.Empty;

    public string RegistrationNumber { get; private set; } = string.Empty;

    public DateOnly ValidFrom { get; private set; }

    public DateOnly ValidTo { get; private set; }

    public Guid? ProofFileId { get; private set; }

    public string? ProofFileName { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    internal static Qualification? Create(Guid auditorId, QualificationDetails details, StoredDocument? proof, DateTimeOffset now)
    {
        var qualification = new Qualification { Id = Guid.CreateVersion7(now), AuditorId = auditorId, CreatedAt = now };
        return qualification.Update(details, proof) ? qualification : null;
    }

    /// <param name="proof">A newly uploaded certificate, or null to keep the one on file.</param>
    /// <returns>False when the period ends on or before the day it starts.</returns>
    public bool Update(QualificationDetails details, StoredDocument? proof)
    {
        if (details.ValidTo <= details.ValidFrom)
        {
            return false;
        }

        SchemeCode = details.SchemeCode.Trim();
        RegistrationNumber = details.RegistrationNumber.Trim().ToUpperInvariant();
        ValidFrom = details.ValidFrom;
        ValidTo = details.ValidTo;
        if (proof is not null)
        {
            ProofFileId = proof.FileId;
            ProofFileName = proof.FileName;
        }

        return true;
    }

    public QualificationStatus StatusOn(DateOnly today) =>
        ValidTo < today ? QualificationStatus.Expired
        : ValidTo <= today.AddDays(Auditor.QualificationAlertDays) ? QualificationStatus.Expiring
        : QualificationStatus.Valid;
}

/// <summary>A company this auditor must not audit.</summary>
public sealed class ConflictDeclaration
{
    private ConflictDeclaration()
    {
    }

    public Guid Id { get; private set; }

    public Guid AuditorId { get; private set; }

    /// <summary>A company in the clients module.</summary>
    public Guid CompanyId { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public DateOnly DeclaredOn { get; private set; }

    internal static ConflictDeclaration Create(Guid auditorId, Guid companyId, string reason, DateOnly today, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(now), AuditorId = auditorId, CompanyId = companyId, Reason = reason, DeclaredOn = today };
}

/// <summary>Days an auditor is on leave, or days an external auditor has declared as available.</summary>
public sealed class AvailabilityPeriod
{
    private AvailabilityPeriod()
    {
    }

    public Guid Id { get; private set; }

    public Guid AuditorId { get; private set; }

    public AvailabilityKind Kind { get; private set; }

    /// <summary>The type of leave, such as annual leave. Empty for declared availability.</summary>
    public string Label { get; private set; } = string.Empty;

    public DateOnly From { get; private set; }

    public DateOnly To { get; private set; }

    internal static AvailabilityPeriod Create(Guid auditorId, AvailabilityKind kind, string label, DateOnly from, DateOnly to, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(now), AuditorId = auditorId, Kind = kind, Label = label, From = from, To = to };
}

public enum CvKind
{
    Education = 1,
    Training = 2,
    Certification = 3,
    Experience = 4,
}

/// <summary>One line of an auditor's CV. Which fields are used depends on the kind.</summary>
/// <param name="Title">The course, the training, the certification or the designation.</param>
/// <param name="Organisation">The college, who gave the training, who issued the certificate or the employer.</param>
/// <param name="Level">Education only, such as a bachelor's degree.</param>
/// <param name="Reference">The grade for education; the certificate number for a certification.</param>
/// <param name="Year">Education only: the year passed.</param>
/// <param name="From">Completed on, issued on, or the first day of the job.</param>
/// <param name="To">Valid to, or the last day of the job. Null when it has no end.</param>
/// <param name="Hours">Training only.</param>
/// <param name="Notes">Experience only: the main work.</param>
public sealed record CvDetails(
    CvKind Kind,
    string Title,
    string Organisation,
    string? Level,
    string? Reference,
    int? Year,
    DateOnly? From,
    DateOnly? To,
    decimal? Hours,
    string? Notes);

/// <summary>Education, training, a professional certification or a job, with its certificate.</summary>
public sealed class CvEntry
{
    public const int TextMaxLength = 200;
    public const int NotesMaxLength = 500;
    public const int FirstYear = 1960;

    private CvEntry()
    {
    }

    public Guid Id { get; private set; }

    public Guid AuditorId { get; private set; }

    public CvKind Kind { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Organisation { get; private set; } = string.Empty;

    public string? Level { get; private set; }

    public string? Reference { get; private set; }

    public int? Year { get; private set; }

    public DateOnly? From { get; private set; }

    public DateOnly? To { get; private set; }

    public decimal? Hours { get; private set; }

    public string? Notes { get; private set; }

    public Guid? FileId { get; private set; }

    public string? FileName { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    internal static CvEntry? Create(Guid auditorId, CvDetails details, StoredDocument? file, DateTimeOffset now)
    {
        var entry = new CvEntry { Id = Guid.CreateVersion7(now), AuditorId = auditorId, Kind = details.Kind, CreatedAt = now };
        return entry.Update(details, file) ? entry : null;
    }

    /// <summary>The kind never changes. Fields the kind does not use are dropped.</summary>
    /// <param name="file">A newly uploaded certificate, or null to keep the one on file.</param>
    /// <returns>False when the entry ends before it starts.</returns>
    public bool Update(CvDetails details, StoredDocument? file)
    {
        if (details.From is { } from && details.To is { } to && to < from)
        {
            return false;
        }

        var education = Kind == CvKind.Education;
        Title = details.Title.Trim();
        Organisation = details.Organisation.Trim();
        Level = education ? Blank(details.Level) : null;
        Reference = education || Kind == CvKind.Certification ? Blank(details.Reference) : null;
        Year = education ? details.Year : null;
        From = education ? null : details.From;
        To = Kind is CvKind.Certification or CvKind.Experience ? details.To : null;
        Hours = Kind == CvKind.Training ? details.Hours : null;
        Notes = Kind == CvKind.Experience ? Blank(details.Notes) : null;
        if (file is not null)
        {
            FileId = file.FileId;
            FileName = file.FileName;
        }

        return true;
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed record PastAuditDetails(string Client, string SchemeCode, DateOnly AuditedOn, int ManDays, string Role);

/// <summary>An audit the person carried out before joining the pool. It counts in their history.</summary>
public sealed class PastAudit
{
    public static readonly IReadOnlyList<string> Roles = ["Lead auditor", "Team auditor", "Observer"];

    private PastAudit()
    {
    }

    public Guid Id { get; private set; }

    public Guid AuditorId { get; private set; }

    /// <summary>The client and the place, as the auditor describes them. Not a company in our records.</summary>
    public string Client { get; private set; } = string.Empty;

    public string SchemeCode { get; private set; } = string.Empty;

    public DateOnly AuditedOn { get; private set; }

    public int ManDays { get; private set; }

    public string Role { get; private set; } = string.Empty;

    public Guid? ProofFileId { get; private set; }

    public string? ProofFileName { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    internal static PastAudit Create(Guid auditorId, PastAuditDetails details, StoredDocument? proof, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        AuditorId = auditorId,
        Client = details.Client.Trim(),
        SchemeCode = details.SchemeCode.Trim(),
        AuditedOn = details.AuditedOn,
        ManDays = details.ManDays,
        Role = details.Role,
        ProofFileId = proof?.FileId,
        ProofFileName = proof?.FileName,
        CreatedAt = now,
    };
}
