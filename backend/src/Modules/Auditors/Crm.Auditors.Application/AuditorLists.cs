namespace Crm.Auditors.Application;

/// <summary>
/// The fixed choices on the auditor forms. They are lists, not enums, because the business
/// will want to add to them without a release.
/// </summary>
public static class AuditorLists
{
    /// <summary>Base cities with where they are, so distance to a facility can be measured.</summary>
    public static readonly IReadOnlyDictionary<string, (double Latitude, double Longitude)> Cities =
        new Dictionary<string, (double, double)>(StringComparer.Ordinal)
        {
            ["Coimbatore"] = (11.0168, 76.9558),
            ["Tiruppur"] = (11.1085, 77.3411),
            ["Karur"] = (10.9601, 78.0766),
            ["Erode"] = (11.341, 77.7172),
            ["Chennai"] = (13.0827, 80.2707),
            ["Bengaluru"] = (12.9716, 77.5946),
            ["Kolkata"] = (22.5726, 88.3639),
            ["Dhaka"] = (23.8103, 90.4125),
            ["Ho Chi Minh City"] = (10.8231, 106.6297),
            ["Ranipet"] = (12.9275, 79.333),
            ["Madurai"] = (9.9252, 78.1198),
            ["Gurugram"] = (28.4595, 77.0266),
            ["Rajapalayam"] = (9.4533, 77.554),
            ["Salem"] = (11.6643, 78.146),
            ["Narayanganj"] = (23.6238, 90.5),
            ["Binh Duong"] = (11.1694, 106.6582),
        };

    public static readonly IReadOnlyList<string> Languages =
        ["English", "Tamil", "Hindi", "Kannada", "Telugu", "Malayalam", "Bengali", "Urdu", "Punjabi", "Vietnamese"];

    public static readonly IReadOnlyList<string> Regions =
        ["South India", "North India", "East India", "West India", "Bangladesh", "Vietnam", "Sri Lanka"];

    public static readonly IReadOnlyList<string> EducationLevels =
        ["Diploma", "Bachelor\u2019s degree", "Master\u2019s degree", "Doctorate", "Higher secondary", "Other"];

    /// <summary>How an engagement type is shown to people.</summary>
    public static string Label(Domain.EmploymentType employment) => employment switch
    {
        Domain.EmploymentType.FullTime => "Full time",
        Domain.EmploymentType.Freelancer => "Freelancer",
        _ => "Contract",
    };

    public static readonly IReadOnlyList<string> LeaveTypes = ["Annual leave", "Sick leave", "Training", "Public holiday"];
}
