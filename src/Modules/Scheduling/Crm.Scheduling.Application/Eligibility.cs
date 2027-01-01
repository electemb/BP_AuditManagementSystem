using System.Globalization;
using Crm.Auditors.Contracts;
using Crm.Clients.Contracts;

namespace Crm.Scheduling.Application;

/// <summary>Another audit an auditor is already booked for.</summary>
public sealed record Booking(Guid AuditId, string Number, Guid AuditorId, Guid CompanyId, DateOnly FirstDay, DateOnly LastDay);

/// <summary>The audit an auditor is checked against.</summary>
/// <param name="RotationMonths">An auditor cannot return to the same client within this time. Zero turns the rule off.</param>
/// <param name="Bookings">The scheduled audits of every auditor, this audit left out.</param>
public sealed record EligibilityCase(
    string SchemeCode,
    string SchemeName,
    Guid CompanyId,
    Guid PayingCompanyId,
    int ManDays,
    DateOnly FirstDay,
    AuditSite Site,
    int RotationMonths,
    IReadOnlyList<Booking> Bookings)
{
    public DateOnly LastDay => FirstDay.AddDays(ManDays - 1);
}

public sealed record RuleResult(bool Passed, string Rule, string Detail);

/// <param name="Score">Lower is better: distance, then language, then cost.</param>
public sealed record EligibilityResult(
    RosterAuditor Auditor,
    bool Eligible,
    IReadOnlyList<RuleResult> Rules,
    int? DistanceKm,
    string? LocalLanguage,
    bool SpeaksLocal,
    decimal Cost,
    decimal Fee,
    double Score);

/// <summary>
/// Who may be given an audit (SRS FR-SCH-06): qualified for the scheme on the audit days, free,
/// no declared conflict, rotation rule met, and onboarded. The rules cannot be skipped; the
/// ranking by distance, language and cost is only advice.
/// </summary>
public static class Eligibility
{
    private const int UnknownDistanceKm = 500;
    private const double LanguagePenalty = 60;

    private static readonly Dictionary<string, string> LanguageByState = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Tamil Nadu"] = "Tamil",
        ["Puducherry"] = "Tamil",
        ["Karnataka"] = "Kannada",
        ["Kerala"] = "Malayalam",
        ["Andhra Pradesh"] = "Telugu",
        ["Telangana"] = "Telugu",
        ["West Bengal"] = "Bengali",
        ["Punjab"] = "Punjabi",
        ["Haryana"] = "Hindi",
        ["Delhi"] = "Hindi",
        ["Uttar Pradesh"] = "Hindi",
        ["Rajasthan"] = "Hindi",
        ["Madhya Pradesh"] = "Hindi",
        ["Bihar"] = "Hindi",
    };

    private static readonly Dictionary<string, string> LanguageByCountry = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Bangladesh"] = "Bengali",
        ["Vietnam"] = "Vietnamese",
    };

    /// <summary>The language spoken on the shop floor, when it is one the pool records. Otherwise null.</summary>
    public static string? LocalLanguage(AuditSite site) =>
        site.State is { Length: > 0 } state && LanguageByState.TryGetValue(state, out var byState) ? byState
        : LanguageByCountry.TryGetValue(site.Country, out var byCountry) ? byCountry
        : null;

    public static EligibilityResult Check(EligibilityCase audit, RosterAuditor auditor)
    {
        var first = audit.FirstDay;
        var last = audit.LastDay;
        var rules = new List<RuleResult>(6)
        {
            Qualified(audit, auditor, first, last),
            Available(audit, auditor, first, last),
            NoConflict(audit, auditor),
            Rotation(audit, auditor, first),
            new(auditor.ConductAccepted, "Code of conduct accepted",
                auditor.ConductAccepted ? $"Version {auditor.ConductVersion}" : "Code of conduct not accepted"),
            new(auditor.Active, "Onboarded and active", auditor.Active ? "Complete" : auditor.StatusNote),
        };

        int? distance = audit.Site is { Latitude: { } latitude, Longitude: { } longitude }
            ? Kilometres(auditor.Latitude, auditor.Longitude, latitude, longitude)
            : null;
        var local = LocalLanguage(audit.Site);
        var speaks = auditor.Languages.Contains(local ?? "English", StringComparer.OrdinalIgnoreCase);
        var cost = auditor.PerAudit ? auditor.Rate : auditor.Rate * audit.ManDays;
        var score = ((distance ?? UnknownDistanceKm) / 10d) + (speaks ? 0 : LanguagePenalty) + ((double)cost / 1000d);

        return new EligibilityResult(
            auditor, rules.TrueForAll(r => r.Passed), rules, distance, local, speaks, cost, auditor.External ? cost : 0m, score);
    }

    /// <summary>Everyone checked: the eligible first, best match first, then the rest by name.</summary>
    public static IReadOnlyList<EligibilityResult> Rank(EligibilityCase audit, IEnumerable<RosterAuditor> auditors) =>
        [.. auditors.Select(a => Check(audit, a))
            .OrderByDescending(r => r.Eligible)
            .ThenBy(r => r.Eligible ? r.Score : 0)
            .ThenBy(r => r.Auditor.FullName, StringComparer.OrdinalIgnoreCase)];

    private static RuleResult Qualified(EligibilityCase audit, RosterAuditor auditor, DateOnly first, DateOnly last)
    {
        var rule = $"Qualified for {audit.SchemeName}";
        var held = auditor.Qualifications.Where(q => q.SchemeCode == audit.SchemeCode).OrderByDescending(q => q.ValidTo).ToList();
        if (held.Count == 0)
        {
            return new(false, rule, $"No {audit.SchemeName} qualification");
        }

        if (held.Find(q => q.ValidFrom <= first && q.ValidTo >= last) is { } covering)
        {
            return new(true, rule, $"Valid to {Day(covering.ValidTo)}");
        }

        var latest = held[0];
        return new(false, rule, latest.ValidTo < last
            ? $"Qualification ends {Day(latest.ValidTo)}, before the audit"
            : $"Qualification starts {Day(latest.ValidFrom)}, after the audit");
    }

    private static RuleResult Available(EligibilityCase audit, RosterAuditor auditor, DateOnly first, DateOnly last)
    {
        const string Rule = "Available";
        if (auditor.Leave.FirstOrDefault(l => Overlap(l.From, l.To, first, last)) is { } leave)
        {
            return new(false, Rule, $"{(leave.Label.Length > 0 ? leave.Label : "Leave")} on these dates");
        }

        // The day before and the day after an audit are kept for travel.
        var travelFrom = first.AddDays(-1);
        var travelTo = last.AddDays(1);
        if (audit.Bookings.FirstOrDefault(b => b.AuditorId == auditor.Id && Overlap(b.FirstDay, b.LastDay, travelFrom, travelTo)) is { } clash)
        {
            return new(false, Rule, $"Audit or travel day clash with {clash.Number}");
        }

        if (auditor.External && !auditor.Available.Any(a => a.From <= first && a.To >= last))
        {
            return new(false, Rule, "Has not declared these dates");
        }

        return new(true, Rule, "Free on these dates");
    }

    private static RuleResult NoConflict(EligibilityCase audit, RosterAuditor auditor)
    {
        const string Rule = "No conflict declared";
        return auditor.Conflicts.FirstOrDefault(c => c.CompanyId == audit.CompanyId || c.CompanyId == audit.PayingCompanyId) is { } conflict
            ? new(false, Rule, $"Declared conflict: {conflict.Reason}")
            : new(true, Rule, "Nothing declared for this client");
    }

    private static RuleResult Rotation(EligibilityCase audit, RosterAuditor auditor, DateOnly first)
    {
        const string Rule = "Rotation rule met";
        if (audit.RotationMonths <= 0)
        {
            return new(true, Rule, "No rotation period is set");
        }

        var limit = first.AddMonths(-audit.RotationMonths);
        var earlier = audit.Bookings
            .Where(b => b.AuditorId == auditor.Id && b.CompanyId == audit.CompanyId && b.FirstDay > limit)
            .OrderByDescending(b => b.FirstDay)
            .FirstOrDefault();
        return earlier is null
            ? new(true, Rule, $"No audit here in {audit.RotationMonths} months")
            : new(false, Rule, $"Booked for this client on {Day(earlier.FirstDay)}");
    }

    private static bool Overlap(DateOnly aFrom, DateOnly aTo, DateOnly bFrom, DateOnly bTo) => aFrom <= bTo && bFrom <= aTo;

    private static string Day(DateOnly day) => day.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>The distance in a straight line, by the haversine formula.</summary>
    public static int Kilometres(double fromLatitude, double fromLongitude, double toLatitude, double toLongitude)
    {
        const double Radians = Math.PI / 180;
        var x = Math.Sin((toLatitude - fromLatitude) * Radians / 2);
        var y = Math.Sin((toLongitude - fromLongitude) * Radians / 2);
        var z = (x * x) + (Math.Cos(fromLatitude * Radians) * Math.Cos(toLatitude * Radians) * y * y);
        return (int)Math.Round(12742 * Math.Asin(Math.Sqrt(z)));
    }
}
