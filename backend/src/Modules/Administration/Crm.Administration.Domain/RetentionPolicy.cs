using Crm.SharedKernel.Retention;

namespace Crm.Administration.Domain;

public enum RetentionUnit
{
    Months,
    Years,
}

public enum RetentionAction
{
    /// <summary>Remove the record.</summary>
    Delete,

    /// <summary>Keep the record without personal data.</summary>
    Anonymise,
}

/// <summary>How long one kind of record is kept, and what the nightly job did last (SRS NFR-PII-06).</summary>
public sealed class RetentionPolicy
{
    public const int MaxKeepFor = 100;

    private RetentionPolicy()
    {
    }

    public RetentionPolicy(RetentionKind kind, int keepFor, RetentionUnit unit, RetentionAction action)
    {
        Id = Guid.CreateVersion7();
        Kind = kind;
        KeepFor = keepFor;
        Unit = unit;
        Action = action;
    }

    public Guid Id { get; private set; }

    public RetentionKind Kind { get; private set; }

    public int KeepFor { get; private set; }

    public RetentionUnit Unit { get; private set; }

    public RetentionAction Action { get; private set; }

    /// <summary>The day the job last started on this kind. Also keeps two servers from doing the same work.</summary>
    public DateOnly? LastRunOn { get; private set; }

    /// <summary>Null until the first run, and when the last run failed.</summary>
    public int? LastRemoved { get; private set; }

    /// <summary>Some kinds only make sense one way: a check-in without its place is as good as deleted, and a log entry cannot be changed.</summary>
    public static IReadOnlyList<RetentionAction> ActionsFor(RetentionKind kind) => kind is RetentionKind.LeadContacts or RetentionKind.ConsentRecords
        ? [RetentionAction.Delete, RetentionAction.Anonymise]
        : [RetentionAction.Delete];

    public static IReadOnlyList<RetentionPolicy> Defaults() =>
    [
        new(RetentionKind.AuditRecords, 7, RetentionUnit.Years, RetentionAction.Delete),
        new(RetentionKind.AuditLog, 7, RetentionUnit.Years, RetentionAction.Delete),
        new(RetentionKind.GpsCheckIns, 2, RetentionUnit.Years, RetentionAction.Delete),
        new(RetentionKind.KycDocuments, 7, RetentionUnit.Years, RetentionAction.Delete),
        new(RetentionKind.LeadContacts, 18, RetentionUnit.Months, RetentionAction.Anonymise),
        new(RetentionKind.AuditorBankDetails, 7, RetentionUnit.Years, RetentionAction.Delete),
        new(RetentionKind.ConsentRecords, 7, RetentionUnit.Years, RetentionAction.Anonymise),
    ];

    /// <summary>Records from before this day have been kept long enough.</summary>
    public DateOnly CutOff(DateOnly today) => today.AddMonths(Unit == RetentionUnit.Years ? -12 * KeepFor : -KeepFor);

    public void Change(int keepFor, RetentionUnit unit, RetentionAction action)
    {
        KeepFor = keepFor;
        Unit = unit;
        Action = action;
    }

    public bool Start(DateOnly today)
    {
        if (LastRunOn == today)
        {
            return false;
        }

        LastRunOn = today;
        LastRemoved = null;
        return true;
    }

    public void Finish(int removed) => LastRemoved = removed;

    public static string NameOf(RetentionKind kind) => kind switch
    {
        RetentionKind.AuditRecords => "Audit records",
        RetentionKind.AuditLog => "Audit log",
        RetentionKind.GpsCheckIns => "GPS check-ins",
        RetentionKind.KycDocuments => "KYC documents",
        RetentionKind.LeadContacts => "Lead contact details",
        RetentionKind.AuditorBankDetails => "Auditor bank details",
        _ => "Consent records",
    };
}
