namespace Crm.Scheduling.Domain;

public enum AuditStatus
{
    /// <summary>Paid for, and waiting for dates and an auditor.</summary>
    ReadyToSchedule,
    Scheduled,

    /// <summary>The auditor has arrived at the facility.</summary>
    InProgress,

    /// <summary>The auditor has left the facility. The portal record and review come next.</summary>
    FieldworkDone,

    /// <summary>With a Reviewer, or approved and not yet submitted on the portal.</summary>
    UnderReview,

    /// <summary>Sent back by the Reviewer. The auditor corrects the record and sends it again.</summary>
    Returned,

    /// <summary>The auditor's record is submitted on the portal, and the report is awaited.</summary>
    SubmittedOnPortal,

    /// <summary>The client has the report.</summary>
    ReportReleased,

    /// <summary>The report named findings, which the facility corrects on the portal.</summary>
    FindingsOpen,

    /// <summary>Nothing is left to do. This is final.</summary>
    Closed,
    Cancelled,
}

/// <summary>How the client is told about the audit (SRS FR-SCH-01).</summary>
public enum CommunicationType
{
    /// <summary>The client gets the exact date.</summary>
    Announced,

    /// <summary>The client gets a date range only.</summary>
    SemiAnnounced,

    /// <summary>The client gets no notice.</summary>
    Unannounced,
}

/// <summary>What is audited, for whom, and the paid engagement it comes from.</summary>
public sealed record AuditSubject(
    Guid ProformaId,
    Guid AgreementId,
    Guid QuotationId,
    Guid EnrollmentId,
    Guid CompanyId,
    Guid PayingCompanyId,
    Guid FacilityId,
    string SchemeCode,
    int ManDays);

/// <param name="WindowFrom">The date range told to the client or shown on offers. Not used for an announced audit.</param>
/// <param name="ClientConfirmed">Only an announced audit is confirmed by the client.</param>
public sealed record AuditDates(CommunicationType Communication, DateOnly? WindowFrom, DateOnly? WindowTo, DateOnly FirstDay, bool ClientConfirmed);

/// <summary>
/// One audit to deliver. It appears once its advance is received or a credit exception is
/// approved, gets its dates, and is then given to an auditor by an accepted offer.
/// The first day on site is kept in a table of its own, because for semi-announced and
/// unannounced audits only some roles may know it (SRS FR-SCH-03, FR-SCH-04).
/// </summary>
public sealed class Audit
{
    public const int NumberMaxLength = 24;
    public const int SchemeCodeMaxLength = 20;

    private readonly List<AuditEvent> _history = [];

    private Audit()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>For example AUD-2027-0001.</summary>
    public string Number { get; private set; } = string.Empty;

    /// <summary>The proforma whose payment cleared this audit. One audit for each.</summary>
    public Guid ProformaId { get; private set; }

    public Guid AgreementId { get; private set; }

    public Guid QuotationId { get; private set; }

    public Guid EnrollmentId { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid PayingCompanyId { get; private set; }

    public Guid FacilityId { get; private set; }

    public string SchemeCode { get; private set; } = string.Empty;

    /// <summary>Days on site.</summary>
    public int ManDays { get; private set; }

    public AuditStatus Status { get; private set; }

    public CommunicationType? Communication { get; private set; }

    public DateOnly? WindowFrom { get; private set; }

    public DateOnly? WindowTo { get; private set; }

    public bool ClientConfirmed { get; private set; }

    /// <summary>Whether a first day is set. Safe to show to anyone; the day itself is in <see cref="Schedule"/>.</summary>
    public bool HasDate { get; private set; }

    /// <summary>The restricted record of the first day on site.</summary>
    public AuditSchedule? Schedule { get; private set; }

    public Guid? AuditorId { get; private set; }

    public DateTimeOffset? AssignedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>What has happened to the audit. Filled only when it is asked for.</summary>
    public IReadOnlyList<AuditEvent> History => _history;

    /// <summary>Whether the audit can still be called off: nobody has arrived yet.</summary>
    public bool CanCancel => Status is AuditStatus.ReadyToSchedule or AuditStatus.Scheduled;

    /// <summary>Whether the exact day is kept from the client before the visit.</summary>
    public bool IsSecret => HasDate && Communication is CommunicationType.SemiAnnounced or CommunicationType.Unannounced;

    /// <summary>Once the auditor has arrived, the day is no longer a secret to anyone who can see the audit.</summary>
    public bool DateIsOpen =>
        Status is not (AuditStatus.ReadyToSchedule or AuditStatus.Scheduled or AuditStatus.Cancelled);

    /// <summary>The auditor has left, so the record on the portal can be kept and followed.</summary>
    public bool IsAfterFieldwork => DateIsOpen && Status != AuditStatus.InProgress;

    /// <summary>The client has the report. From then on Sales may see the portal record (SRS section 2.3).</summary>
    public bool IsReleased => CanClose || Status == AuditStatus.Closed;

    /// <summary>The report is out and the audit is not closed, so findings are recorded and followed.</summary>
    public bool CanClose => Status is AuditStatus.ReportReleased or AuditStatus.FindingsOpen;

    /// <summary>Fieldwork is done and the auditor is completing the record, for the first time or after a return.</summary>
    public bool AwaitsSubmission => Status is AuditStatus.FieldworkDone or AuditStatus.Returned;

    public static string NumberFor(int year, int sequence) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"AUD-{year}-{sequence:D4}");

    public static Audit Create(string number, AuditSubject subject, DateTimeOffset now)
    {
        var audit = New(number, subject, now);
        audit.Record(AuditEventKind.ReadyToSchedule, "Cleared by Finance", now);
        return audit;
    }

    private static Audit New(string number, AuditSubject subject, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        Number = number,
        ProformaId = subject.ProformaId,
        AgreementId = subject.AgreementId,
        QuotationId = subject.QuotationId,
        EnrollmentId = subject.EnrollmentId,
        CompanyId = subject.CompanyId,
        PayingCompanyId = subject.PayingCompanyId,
        FacilityId = subject.FacilityId,
        SchemeCode = subject.SchemeCode,
        ManDays = Math.Max(1, subject.ManDays),
        Status = AuditStatus.ReadyToSchedule,
        CreatedAt = now,
        UpdatedAt = now,
    };

    /// <summary>The last day on site for an audit that starts on the given day.</summary>
    public DateOnly LastDayFrom(DateOnly firstDay) => firstDay.AddDays(ManDays - 1);

    /// <summary>
    /// Sets or changes the dates while the audit waits for an auditor.
    /// </summary>
    /// <returns>The change to keep in the restricted history, or null when the audit is not waiting for an auditor or the dates do not fit together.</returns>
    public AuditScheduleChange? SetDates(AuditDates dates, Guid changedBy, DateTimeOffset now)
    {
        return Status == AuditStatus.ReadyToSchedule ? MoveDates(dates, changedBy, now) : null;
    }

    /// <summary>
    /// Moves the dates of an audit that already has an auditor (SRS FR-SCH-12). The auditor keeps
    /// it; whether they can still take it is for the caller to check.
    /// </summary>
    /// <returns>The change to keep in the restricted history, or null when the audit is not booked or the dates do not fit together.</returns>
    public AuditScheduleChange? Reschedule(AuditDates dates, AuditChangeTerms terms, Guid changedBy, DateTimeOffset now)
    {
        if (Status != AuditStatus.Scheduled || MoveDates(dates, changedBy, now) is not { } change)
        {
            return null;
        }

        Record(AuditEventKind.Rescheduled, terms.Reason, now, terms);
        return change;
    }

    /// <summary>Calls the audit off. This is final.</summary>
    public bool Cancel(AuditChangeTerms terms, DateTimeOffset now)
    {
        if (!CanCancel)
        {
            return false;
        }

        Status = AuditStatus.Cancelled;
        UpdatedAt = now;
        Record(AuditEventKind.Cancelled, terms.Reason, now, terms);
        return true;
    }

    private void Record(AuditEventKind kind, string? detail, DateTimeOffset now, AuditChangeTerms? terms = null) =>
        _history.Add(new AuditEvent(Id, kind, detail, terms?.RequestedBy, terms?.Charge, now));

    private AuditScheduleChange? MoveDates(AuditDates dates, Guid changedBy, DateTimeOffset now)
    {
        var announced = dates.Communication == CommunicationType.Announced;
        if (!announced)
        {
            if (dates.WindowFrom is not { } from || dates.WindowTo is not { } to || to < from || dates.FirstDay < from || dates.FirstDay > to)
            {
                return null;
            }
        }

        var before = Schedule?.FirstDay;
        Communication = dates.Communication;
        WindowFrom = announced ? null : dates.WindowFrom;
        WindowTo = announced ? null : dates.WindowTo;
        ClientConfirmed = announced && dates.ClientConfirmed;
        HasDate = true;
        if (Schedule is null)
        {
            Schedule = new AuditSchedule(Id, dates.FirstDay);
        }
        else
        {
            Schedule.MoveTo(dates.FirstDay);
        }

        UpdatedAt = now;
        return new AuditScheduleChange(Id, before, dates.FirstDay, changedBy, now);
    }

    /// <summary>Gives the audit to an auditor who has agreed.</summary>
    public bool Assign(Guid auditorId, DateTimeOffset now, string? auditorName = null)
    {
        if (Status != AuditStatus.ReadyToSchedule || !HasDate)
        {
            return false;
        }

        AuditorId = auditorId;
        AssignedAt = now;
        Status = AuditStatus.Scheduled;
        UpdatedAt = now;
        Record(AuditEventKind.Scheduled, auditorName is null ? null : $"Accepted by {auditorName}", now);
        return true;
    }

    /// <summary>Takes the audit back from its auditor, so that another can be chosen (SRS FR-SCH-12).</summary>
    public bool Unassign(DateTimeOffset now, string? reason = null)
    {
        if (Status != AuditStatus.Scheduled)
        {
            return false;
        }

        AuditorId = null;
        AssignedAt = null;
        Status = AuditStatus.ReadyToSchedule;
        UpdatedAt = now;
        Record(AuditEventKind.Reassigned, reason, now);
        return true;
    }

    /// <summary>The auditor has arrived on the planned day or later.</summary>
    public bool Arrive(DateTimeOffset now)
    {
        if (Status != AuditStatus.Scheduled || AuditorId is null || Schedule is null)
        {
            return false;
        }

        Status = AuditStatus.InProgress;
        UpdatedAt = now;
        Record(AuditEventKind.InProgress, "Checked in", now);
        return true;
    }

    /// <summary>
    /// The office confirms that the auditor arrived on the given day. The first day becomes that day.
    /// </summary>
    /// <param name="change">The change of the first day to keep, when the day moved.</param>
    public bool ArriveOn(DateOnly day, Guid confirmedBy, DateTimeOffset now, out AuditScheduleChange? change)
    {
        change = null;
        if (Status != AuditStatus.Scheduled || AuditorId is null || Schedule is not { } schedule)
        {
            return false;
        }

        if (schedule.FirstDay != day)
        {
            change = new AuditScheduleChange(Id, schedule.FirstDay, day, confirmedBy, now);
            schedule.MoveTo(day);
        }

        Status = AuditStatus.InProgress;
        UpdatedAt = now;
        Record(AuditEventKind.InProgress, "Confirmed by Operations", now);
        return true;
    }

    /// <summary>The auditor has left the facility.</summary>
    /// <param name="reason">Why the office ended it for the auditor. Null when the auditor checked out.</param>
    public bool FinishFieldwork(DateTimeOffset now, string? reason = null)
    {
        if (Status != AuditStatus.InProgress)
        {
            return false;
        }

        Status = AuditStatus.FieldworkDone;
        UpdatedAt = now;
        Record(AuditEventKind.FieldworkDone, reason ?? "Checked out", now);
        return true;
    }

    public bool SendForReview(string reviewerName, DateTimeOffset now)
    {
        if (!AwaitsSubmission)
        {
            return false;
        }

        Status = AuditStatus.UnderReview;
        UpdatedAt = now;
        Record(AuditEventKind.UnderReview, $"Sent to {reviewerName}", now);
        return true;
    }

    public bool ReturnFromReview(string reason, DateTimeOffset now)
    {
        if (Status != AuditStatus.UnderReview)
        {
            return false;
        }

        Status = AuditStatus.Returned;
        UpdatedAt = now;
        Record(AuditEventKind.Returned, reason, now);
        return true;
    }

    /// <summary>The audit stays under review until it is submitted on the portal.</summary>
    public void RecordReviewApproval(string? comments, DateTimeOffset now)
    {
        UpdatedAt = now;
        Record(AuditEventKind.ReviewApproved, comments, now);
    }

    /// <summary>An approved review comes before the submission, unless the scheme needs none (acceptance criterion AC 6).</summary>
    public bool CanSubmitOnPortal(bool reviewNeeded, bool reviewApproved) =>
        Status == AuditStatus.UnderReview ? reviewApproved : AwaitsSubmission && !reviewNeeded;

    public void SubmitOnPortal(string detail, DateTimeOffset now)
    {
        Status = AuditStatus.SubmittedOnPortal;
        UpdatedAt = now;
        Record(AuditEventKind.SubmittedOnPortal, detail, now);
    }

    public bool ReleaseReport(string detail, DateTimeOffset now)
    {
        if (Status != AuditStatus.SubmittedOnPortal)
        {
            return false;
        }

        Status = AuditStatus.ReportReleased;
        UpdatedAt = now;
        Record(AuditEventKind.ReportReleased, detail, now);
        return true;
    }

    /// <summary>A finding was added from the portal. Only the first one moves the audit.</summary>
    public void OpenFindings(DateTimeOffset now)
    {
        if (Status != AuditStatus.ReportReleased)
        {
            return;
        }

        Status = AuditStatus.FindingsOpen;
        UpdatedAt = now;
        Record(AuditEventKind.FindingsOpen, null, now);
    }

    /// <summary>Ends the audit. Whether every finding is closed is for the caller to check.</summary>
    public bool Close(string detail, DateTimeOffset now)
    {
        if (!CanClose)
        {
            return false;
        }

        Status = AuditStatus.Closed;
        UpdatedAt = now;
        Record(AuditEventKind.Closed, detail, now);
        return true;
    }
}

/// <summary>The first day on site. Read only through the date guard.</summary>
public sealed class AuditSchedule
{
    private AuditSchedule()
    {
    }

    internal AuditSchedule(Guid auditId, DateOnly firstDay)
    {
        AuditId = auditId;
        FirstDay = firstDay;
    }

    public Guid AuditId { get; private set; }

    public DateOnly FirstDay { get; private set; }

    internal void MoveTo(DateOnly firstDay) => FirstDay = firstDay;
}

/// <summary>One change of the first day. Kept apart from the audit log, which people without access to secret dates can read.</summary>
public sealed class AuditScheduleChange
{
    private AuditScheduleChange()
    {
    }

    internal AuditScheduleChange(Guid auditId, DateOnly? oldDay, DateOnly newDay, Guid changedBy, DateTimeOffset changedAt)
    {
        Id = Guid.CreateVersion7();
        AuditId = auditId;
        OldDay = oldDay;
        NewDay = newDay;
        ChangedBy = changedBy;
        ChangedAt = changedAt;
    }

    public Guid Id { get; private set; }

    public Guid AuditId { get; private set; }

    public DateOnly? OldDay { get; private set; }

    public DateOnly NewDay { get; private set; }

    public Guid ChangedBy { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }
}
