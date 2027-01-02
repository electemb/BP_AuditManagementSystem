namespace Crm.Clients.Domain.Privacy;

public enum DataRequestType
{
    /// <summary>Send the person a copy of their data.</summary>
    Access,
    Correction,

    /// <summary>Erase what may be erased. Invoices and audit records are kept as the law requires.</summary>
    Deletion,
}

/// <summary>What a person asked about their own data, to be answered within 30 days (SRS NFR-PII-04).</summary>
public sealed class DataRequest
{
    public const int NumberMaxLength = 16;
    public const int PersonMaxLength = 200;
    public const int TextMaxLength = 1000;
    public const int DaysToAnswer = 30;

    private DataRequest()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>For example DR-001.</summary>
    public string Number { get; private set; } = string.Empty;

    public DataRequestType Type { get; private set; }

    public string PersonName { get; private set; } = string.Empty;

    public Guid CompanyId { get; private set; }

    public DateOnly ReceivedOn { get; private set; }

    public DateOnly DueOn { get; private set; }

    /// <summary>Someone made sure the request comes from the person. Needed before any data is sent.</summary>
    public bool IdentityChecked { get; private set; }

    public string Details { get; private set; } = string.Empty;

    public DateOnly? CompletedOn { get; private set; }

    /// <summary>What was done about it.</summary>
    public string? Outcome { get; private set; }

    /// <summary>Null when the person asked through their own link.</summary>
    public Guid? RecordedBy { get; private set; }

    public Guid? CompletedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static string NumberFor(int sequence) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"DR-{sequence:D3}");

    public static DataRequest Receive(
        string number, DataRequestType type, string personName, Guid companyId, DateOnly receivedOn, bool identityChecked, string details, Guid? recordedBy, DateTimeOffset now) => new()
        {
            Id = Guid.CreateVersion7(now),
            Number = number,
            Type = type,
            PersonName = personName.Trim(),
            CompanyId = companyId,
            ReceivedOn = receivedOn,
            DueOn = receivedOn.AddDays(DaysToAnswer),
            IdentityChecked = identityChecked,
            Details = details.Trim(),
            RecordedBy = recordedBy,
            CreatedAt = now,
        };

    public void ConfirmIdentity() => IdentityChecked = true;

    public bool Complete(string outcome, Guid by, DateOnly today)
    {
        if (CompletedOn is not null || !IdentityChecked)
        {
            return false;
        }

        Outcome = outcome.Trim();
        CompletedBy = by;
        CompletedOn = today;
        return true;
    }
}
