namespace Crm.Clients.Domain.Commercial;

/// <summary>Where the client is, which decides the currency a rate card is priced in.</summary>
public enum RateRegion
{
    India = 0,
    International = 1,
}

/// <summary>Factories with up to this many workers take this many man-days.</summary>
public sealed record SizeBand(int WorkersUpTo, int ManDays);

/// <summary>One fee on a quotation before it is saved.</summary>
public sealed record FeeLine(string Item, decimal Quantity, decimal Rate);

public sealed record RateCardDetails(
    string SchemeCode,
    RateRegion Region,
    decimal DayRate,
    decimal ReportFee,
    decimal LodgingPerNight,
    decimal PortalFee,
    DateOnly ValidFrom,
    DateOnly ValidTo,
    IReadOnlyList<SizeBand> Bands);

/// <summary>
/// The prices that fill a new quotation for one scheme and region (SRS FR-QT-02).
/// Changing a rate card does not alter quotations already made.
/// </summary>
public sealed class RateCard
{
    public const string AuditLine = "Audit man-days";
    public const string TravelLine = "Travel";
    public const string LodgingLine = "Lodging";
    public const string ReportLine = "Report fee";

    /// <summary>A band with this many workers or more covers every larger factory.</summary>
    public const int OpenEndedWorkers = 99999;

    private readonly List<RateCardBand> _bands = [];

    private RateCard()
    {
    }

    public Guid Id { get; private set; }

    public string SchemeCode { get; private set; } = string.Empty;

    public RateRegion Region { get; private set; }

    /// <summary>INR for India, USD for everywhere else.</summary>
    public string Currency { get; private set; } = string.Empty;

    public decimal DayRate { get; private set; }

    public decimal ReportFee { get; private set; }

    public decimal LodgingPerNight { get; private set; }

    public decimal PortalFee { get; private set; }

    public DateOnly ValidFrom { get; private set; }

    public DateOnly ValidTo { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<RateCardBand> Bands => _bands;

    public static string CurrencyOf(RateRegion region) => region == RateRegion.India ? Currencies.Rupee : Currencies.Dollar;

    public static RateRegion RegionOf(string country) =>
        string.Equals(country, Currencies.HomeCountry, StringComparison.OrdinalIgnoreCase) ? RateRegion.India : RateRegion.International;

    public static RateCard Create(RateCardDetails details, DateTimeOffset now)
    {
        var card = new RateCard { Id = Guid.CreateVersion7(now), CreatedAt = now };
        card.Update(details, now);
        return card;
    }

    public void Update(RateCardDetails details, DateTimeOffset now)
    {
        SchemeCode = details.SchemeCode.Trim();
        Region = details.Region;
        Currency = CurrencyOf(details.Region);
        DayRate = details.DayRate;
        ReportFee = details.ReportFee;
        LodgingPerNight = details.LodgingPerNight;
        PortalFee = details.PortalFee;
        ValidFrom = details.ValidFrom;
        ValidTo = details.ValidTo;
        _bands.Clear();
        _bands.AddRange(details.Bands.OrderBy(b => b.WorkersUpTo).Select(b => new RateCardBand(b.WorkersUpTo, b.ManDays)));
        UpdatedAt = now;
    }

    public RateCardDetails ToDetails() => new(
        SchemeCode, Region, DayRate, ReportFee, LodgingPerNight, PortalFee, ValidFrom, ValidTo,
        [.. _bands.Select(b => new SizeBand(b.WorkersUpTo, b.ManDays))]);

    public bool IsValidOn(DateOnly day) => day >= ValidFrom && day <= ValidTo;

    /// <summary>The first band the factory fits in. A factory larger than every band takes the largest band's days.</summary>
    public int ManDaysFor(int workers)
    {
        var ordered = _bands.OrderBy(b => b.WorkersUpTo).ToList();
        return (ordered.Find(b => workers <= b.WorkersUpTo) ?? ordered[^1]).ManDays;
    }

    /// <summary>The fees a new quotation starts with for a factory of this size.</summary>
    public IReadOnlyList<FeeLine> FeesFor(int workers)
    {
        var days = ManDaysFor(workers);
        return
        [
            new FeeLine(AuditLine, days, DayRate),
            new FeeLine(TravelLine, 1, Currencies.TravelAllowance(Currency)),
            new FeeLine(LodgingLine, Math.Max(1, days - 1), LodgingPerNight),
            new FeeLine(ReportLine, 1, ReportFee),
        ];
    }
}

public sealed class RateCardBand
{
    private RateCardBand()
    {
    }

    internal RateCardBand(int workersUpTo, int manDays)
    {
        WorkersUpTo = workersUpTo;
        ManDays = manDays;
    }

    public int WorkersUpTo { get; private set; }

    public int ManDays { get; private set; }
}

/// <summary>The two currencies the business quotes in.</summary>
public static class Currencies
{
    public const string Rupee = "INR";
    public const string Dollar = "USD";
    public const string HomeCountry = "India";

    /// <summary>The flat travel amount a new quotation starts with. Sales changes the line when the trip costs more.</summary>
    public static decimal TravelAllowance(string currency) => currency == Dollar ? 380m : 6500m;

    public static string For(string country) => RateCard.CurrencyOf(RateCard.RegionOf(country));
}

/// <summary>The Indian financial year, April to March, that document numbers carry.</summary>
public static class FinancialYear
{
    /// <summary>2026-27 for any day from 1 April 2026 to 31 March 2027.</summary>
    public static string Of(DateOnly day)
    {
        var start = day.Month >= 4 ? day.Year : day.Year - 1;
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{start}-{(start + 1) % 100:D2}");
    }
}
