namespace Crm.Clients.Application;

/// <summary>
/// The fixed choices on the lead, company and facility forms. They are lists, not enums,
/// because the business will want to add to them without a release.
/// </summary>
public static class ClientLists
{
    public static readonly IReadOnlyList<string> LeadSources =
        ["Website", "Referral", "Trade fair", "Brand nomination", "Cold call", "WhatsApp"];

    public static readonly IReadOnlyList<string> LostReasons =
        ["Price", "Chose another firm", "No longer needed", "No reply"];

    public static readonly IReadOnlyList<string> Countries =
    [
        "India", "Bangladesh", "Vietnam", "Sri Lanka", "Cambodia", "Sweden", "United Kingdom", "United States",
        "Germany", "Netherlands",
    ];

    /// <summary>Countries whose clients' data belongs in the EU region.</summary>
    public static readonly IReadOnlyList<string> EuCountries = ["Sweden", "Germany", "Netherlands"];

    public static readonly IReadOnlyList<string> IndianStates =
    [
        "Andhra Pradesh", "Gujarat", "Haryana", "Karnataka", "Kerala", "Maharashtra", "Punjab", "Rajasthan",
        "Tamil Nadu", "Telangana", "Uttar Pradesh", "West Bengal",
    ];

    public static readonly IReadOnlyList<string> ContactRoles =
        ["Facility head", "EHS manager", "Billing contact", "Brand sourcing lead", "HR manager", "Other"];

    public static readonly IReadOnlyList<string> ConsentChannels = ["Signed form", ClientLinkChannel, "Email"];

    public const string ClientLinkChannel = "Client link";

    public const string EnvironmentalPermit = "Environmental permit";
    public const string Pan = "PAN";

    public static readonly IReadOnlyList<string> KycDocumentTypes =
        ["Incorporation certificate", "GST or tax registration", Pan, "Authorised signatory ID", EnvironmentalPermit];

    public static readonly IReadOnlyList<string> FacilityTypes =
    [
        "Knitwear", "Woven garments", "Dyeing", "Printing", "Processing", "Spinning", "Home textiles", "Leather",
        "Footwear", "Denim", "Garments", "Knits",
    ];

    public static readonly IReadOnlyList<string> Processes =
    [
        "Knitting", "Weaving", "Spinning", "Dyeing", "Bleaching", "Printing", "Washing", "Cutting", "Sewing",
        "Stitching", "Finishing", "Packing", "Tanning", "Lasting",
    ];
}
