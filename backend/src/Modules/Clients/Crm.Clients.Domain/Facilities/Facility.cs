namespace Crm.Clients.Domain.Facilities;

public sealed record FacilityDetails(
    string Name,
    string? Type,
    string? Products,
    int Workers,
    IReadOnlyList<string> Processes,
    bool WastewaterTreatedOnSite,
    string? Address,
    string? City,
    string? PostalCode,
    double? Latitude,
    double? Longitude);

/// <summary>A factory we audit. It belongs to one company and has one ID on each scheme's portal.</summary>
public sealed class Facility
{
    public const int NameMaxLength = 200;

    private readonly List<FacilityPortalId> _portalIds = [];
    private readonly List<FacilityBlackout> _blackouts = [];

    private Facility()
    {
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Type { get; private set; }

    public string? Products { get; private set; }

    public int Workers { get; private set; }

    public List<string> Processes { get; private set; } = [];

    public bool WastewaterTreatedOnSite { get; private set; }

    public string? Address { get; private set; }

    public string? City { get; private set; }

    public string? PostalCode { get; private set; }

    /// <summary>The pin an auditor's check-in distance is measured from.</summary>
    public double? Latitude { get; private set; }

    public double? Longitude { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<FacilityPortalId> PortalIds => _portalIds;

    /// <summary>Holidays and shutdowns, avoided when an announced or semi-announced audit is dated.</summary>
    public IReadOnlyList<FacilityBlackout> Blackouts => _blackouts;

    /// <summary>Days on site for one audit, from the number of workers.</summary>
    public int ManDays => ManDaysFor(Workers);

    public static int ManDaysFor(int workers) => workers switch
    {
        <= 200 => 1,
        <= 500 => 2,
        <= 1000 => 3,
        _ => 4,
    };

    public static Facility Create(Guid companyId, FacilityDetails details, DateTimeOffset now)
    {
        var facility = new Facility { Id = Guid.CreateVersion7(now), CompanyId = companyId, CreatedAt = now };
        facility.Update(details, now);
        return facility;
    }

    public void Update(FacilityDetails details, DateTimeOffset now)
    {
        Name = details.Name.Trim();
        Type = Clean(details.Type);
        Products = Clean(details.Products);
        Workers = details.Workers;
        Processes = [.. details.Processes.Select(p => p.Trim()).Where(p => p.Length > 0).Distinct()];
        WastewaterTreatedOnSite = details.WastewaterTreatedOnSite;
        Address = Clean(details.Address);
        City = Clean(details.City);
        PostalCode = Clean(details.PostalCode);
        Latitude = details.Latitude;
        Longitude = details.Longitude;
        UpdatedAt = now;
    }

    /// <summary>Sets the portal IDs, leaving unchanged ones untouched. An empty value removes the ID.</summary>
    public void SetPortalIds(IEnumerable<KeyValuePair<string, string?>> idsByScheme)
    {
        var wanted = idsByScheme
            .Where(p => !string.IsNullOrWhiteSpace(p.Value))
            .ToDictionary(p => p.Key.Trim().ToUpperInvariant(), p => p.Value!.Trim());

        _portalIds.RemoveAll(existing => !wanted.TryGetValue(existing.SchemeCode, out var value) || value != existing.Value);
        foreach (var (scheme, value) in wanted)
        {
            if (_portalIds.TrueForAll(existing => existing.SchemeCode != scheme))
            {
                _portalIds.Add(new FacilityPortalId(scheme, value));
            }
        }
    }

    public void SetBlackouts(IEnumerable<FacilityBlackout> blackouts)
    {
        _blackouts.Clear();
        _blackouts.AddRange(blackouts.OrderBy(b => b.StartsOn));
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>A facility's ID on one scheme's portal. No two facilities share an ID on the same portal.</summary>
public sealed class FacilityPortalId
{
    public const int ValueMaxLength = 60;

    private FacilityPortalId()
    {
    }

    internal FacilityPortalId(string schemeCode, string value)
    {
        SchemeCode = schemeCode;
        Value = value;
    }

    public string SchemeCode { get; private set; } = string.Empty;

    public string Value { get; private set; } = string.Empty;
}

public sealed class FacilityBlackout
{
    public const int ReasonMaxLength = 200;

    private FacilityBlackout()
    {
    }

    public FacilityBlackout(DateOnly startsOn, DateOnly endsOn, string? reason)
    {
        StartsOn = startsOn;
        EndsOn = endsOn;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public DateOnly StartsOn { get; private set; }

    public DateOnly EndsOn { get; private set; }

    public string? Reason { get; private set; }
}
