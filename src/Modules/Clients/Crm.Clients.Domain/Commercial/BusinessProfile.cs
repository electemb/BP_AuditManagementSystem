namespace Crm.Clients.Domain.Commercial;

/// <param name="AppName">What the application is called in the menu, on the sign-in page and in the browser tab.</param>
public sealed record BusinessDetails(
    string AppName,
    string TradingName,
    string LegalName,
    string Gstin,
    string Pan,
    string State,
    string Phone,
    string Email,
    string Address,
    int AdvancePercent,
    decimal DiscountLimitPercent,
    decimal GstRatePercent,
    string SacCode,
    string LutNumber);

/// <summary>
/// The organisation's own details printed on quotations and agreements, and the commercial
/// rules applied to them. There is one row; it is created the first time it is saved.
/// </summary>
public sealed class BusinessProfile
{
    public const int SingleId = 1;
    public const int NameMaxLength = 200;
    public const int AddressMaxLength = 500;
    public const int ShortMaxLength = 40;
    public const int AppNameMaxLength = 60;
    public const string DefaultAppName = "Audit CRM";

    private BusinessProfile()
    {
    }

    public int Id { get; private set; }

    /// <summary>Shown in the menu, on the sign-in page and in the browser tab.</summary>
    public string AppName { get; private set; } = DefaultAppName;

    /// <summary>The organisation's own logo. While there is none, the built-in one is shown.</summary>
    public Guid? LogoFileId { get; private set; }

    public string? LogoFileName { get; private set; }

    public string TradingName { get; private set; } = string.Empty;

    public string LegalName { get; private set; } = string.Empty;

    public string Gstin { get; private set; } = string.Empty;

    public string Pan { get; private set; } = string.Empty;

    /// <summary>A client in the same state pays CGST and SGST; one elsewhere in India pays IGST.</summary>
    public string State { get; private set; } = string.Empty;

    public string Phone { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string Address { get; private set; } = string.Empty;

    /// <summary>The share of the fee collected before an audit is scheduled, offered when an agreement is made.</summary>
    public int AdvancePercent { get; private set; }

    /// <summary>A discount above this needs an Admin's approval before the quotation can go out (SRS FR-QT-03).</summary>
    public decimal DiscountLimitPercent { get; private set; }

    public decimal GstRatePercent { get; private set; }

    public string SacCode { get; private set; } = string.Empty;

    /// <summary>The letter of undertaking that lets exports go out without tax.</summary>
    public string LutNumber { get; private set; } = string.Empty;

    public Guid? UpdatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    /// <summary>What applies until an Admin saves the organisation's own details.</summary>
    public static BusinessProfile Default()
    {
        var profile = new BusinessProfile { Id = SingleId };
        profile.Apply(new BusinessDetails(
            DefaultAppName, "Blue Planet Assurance", "Blue Planet Assurance", string.Empty, string.Empty, "Tamil Nadu", string.Empty, string.Empty,
            string.Empty, AdvancePercent: 100, DiscountLimitPercent: 10, GstRatePercent: 18, SacCode: "998349", LutNumber: string.Empty));
        return profile;
    }

    public void Update(BusinessDetails details, Guid by, DateTimeOffset now)
    {
        Apply(details);
        UpdatedBy = by;
        UpdatedAt = now;
    }

    public void SetLogo(Guid fileId, string fileName, Guid by, DateTimeOffset now)
    {
        LogoFileId = fileId;
        LogoFileName = fileName;
        UpdatedBy = by;
        UpdatedAt = now;
    }

    private void Apply(BusinessDetails details)
    {
        AppName = details.AppName.Trim();
        TradingName = details.TradingName.Trim();
        LegalName = details.LegalName.Trim();
        Gstin = details.Gstin.Trim().ToUpperInvariant();
        Pan = details.Pan.Trim().ToUpperInvariant();
        State = details.State.Trim();
        Phone = details.Phone.Trim();
        Email = details.Email.Trim();
        Address = details.Address.Trim();
        AdvancePercent = details.AdvancePercent;
        DiscountLimitPercent = details.DiscountLimitPercent;
        GstRatePercent = details.GstRatePercent;
        SacCode = details.SacCode.Trim();
        LutNumber = details.LutNumber.Trim();
    }
}
