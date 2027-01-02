namespace Crm.SharedKernel.Retention;

/// <summary>The kinds of record that are kept for a limited time (SRS NFR-PII-06).</summary>
public enum RetentionKind
{
    AuditRecords,
    AuditLog,
    GpsCheckIns,
    KycDocuments,
    LeadContacts,
    AuditorBankDetails,
    ConsentRecords,
}

/// <summary>
/// Removes one kind of record when its time is up. Each module does this for its own tables.
/// Running it again must do no harm.
/// </summary>
public interface IRetentionTask
{
    RetentionKind Kind { get; }

    /// <param name="before">Records from before this moment go.</param>
    /// <param name="anonymise">Keep the record without personal data, instead of deleting it.</param>
    /// <returns>How many records were removed or anonymised.</returns>
    Task<int> RunAsync(DateTimeOffset before, bool anonymise, CancellationToken cancellationToken);
}
