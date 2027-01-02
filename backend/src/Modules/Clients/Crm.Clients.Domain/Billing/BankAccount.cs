namespace Crm.Clients.Domain.Billing;

public sealed record BankAccountDetails(string BankName, string AccountName, string AccountNumber, string? Ifsc, string? Swift, string Currency);

/// <summary>
/// One of the organisation's own bank accounts. It is printed on a proforma in its currency
/// under "Pay to", and chosen when a payment is recorded.
/// </summary>
public sealed class BankAccount
{
    public const int NameMaxLength = 200;
    public const int NumberMaxLength = 34;
    public const int CodeMaxLength = 11;

    private BankAccount()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>The bank and branch, as the client should read it.</summary>
    public string BankName { get; private set; } = string.Empty;

    public string AccountName { get; private set; } = string.Empty;

    public string AccountNumber { get; private set; } = string.Empty;

    public string? Ifsc { get; private set; }

    public string? Swift { get; private set; }

    /// <summary>INR or USD. A proforma shows the account in its own currency.</summary>
    public string Currency { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static BankAccount Create(BankAccountDetails details, DateTimeOffset now)
    {
        var account = new BankAccount { Id = Guid.CreateVersion7(), CreatedAt = now };
        account.Update(details);
        return account;
    }

    public void Update(BankAccountDetails details)
    {
        BankName = details.BankName.Trim();
        AccountName = details.AccountName.Trim();
        AccountNumber = details.AccountNumber.Trim();
        Ifsc = Clean(details.Ifsc);
        Swift = Clean(details.Swift);
        Currency = details.Currency;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();
}
