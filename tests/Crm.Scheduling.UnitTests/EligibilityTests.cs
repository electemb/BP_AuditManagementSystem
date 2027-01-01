using Crm.Auditors.Contracts;
using Crm.Clients.Contracts;
using Crm.Scheduling.Application;
using Crm.Scheduling.Domain;

namespace Crm.Scheduling.UnitTests;

public sealed class EligibilityTests
{
    private const string Scheme = "SMETA";
    private static readonly Guid Company = Guid.NewGuid();
    private static readonly Guid Payer = Guid.NewGuid();
    private static readonly DateOnly FirstDay = new(2027, 3, 10);

    // Tiruppur, Tamil Nadu.
    private static readonly AuditSite Site = new(Guid.NewGuid(), "Unit 1", "Tiruppur", "12 Mill Road, Tiruppur", 11.1085, 77.3411, Company, "Northloom", "Northloom Knits", "India", "Tamil Nadu", []);

    private static EligibilityCase Case(int rotationMonths = 24, params Booking[] bookings) =>
        new(Scheme, "Sedex SMETA", Company, Payer, 2, FirstDay, Site, rotationMonths, bookings);

    private static RosterAuditor Auditor(
        bool external = false,
        bool active = true,
        bool accepted = true,
        decimal rate = 4000m,
        bool perAudit = false,
        string[]? languages = null,
        (double Lat, double Lng)? at = null,
        RosterQualification[]? qualifications = null,
        RosterPeriod[]? leave = null,
        RosterPeriod[]? available = null,
        RosterConflict[]? conflicts = null) => new(
            Guid.NewGuid(), "Asha", external, external ? "Freelancer" : "Full time", null, "Coimbatore", at?.Lat ?? 11.0168, at?.Lng ?? 76.9558,
            languages ?? ["English", "Tamil"], "1.0", accepted,
            active, active ? string.Empty : "Onboarding incomplete", perAudit, rate,
            qualifications ?? [new RosterQualification(Scheme, new DateOnly(2026, 1, 1), new DateOnly(2028, 1, 1))],
            leave ?? [], available ?? [], conflicts ?? []);

    private static RuleResult Rule(EligibilityResult result, string startsWith) => result.Rules.Single(r => r.Rule.StartsWith(startsWith, StringComparison.Ordinal));

    [Fact]
    public void An_employee_with_a_valid_qualification_and_nothing_booked_is_eligible()
    {
        var result = Eligibility.Check(Case(), Auditor());

        Assert.True(result.Eligible);
        Assert.Equal(6, result.Rules.Count);
        Assert.Equal("Version 1.0", Rule(result, "Code of conduct").Detail);
    }

    [Fact]
    public void An_auditor_who_has_not_accepted_the_code_of_conduct_is_not_eligible()
    {
        var result = Eligibility.Check(Case(), Auditor(accepted: false));

        Assert.False(result.Eligible);
        var rule = Rule(result, "Code of conduct");
        Assert.False(rule.Passed);
        Assert.Equal("Code of conduct not accepted", rule.Detail);
        Assert.True(result.SpeaksLocal);
        Assert.Equal("Tamil", result.LocalLanguage);
        Assert.Equal(8000m, result.Cost);
        Assert.Equal(0m, result.Fee);
        Assert.InRange(result.DistanceKm!.Value, 35, 50);
    }

    [Fact]
    public void The_qualification_must_cover_the_last_day_on_site()
    {
        var ends = Auditor(qualifications: [new RosterQualification(Scheme, new DateOnly(2026, 1, 1), FirstDay)]);
        var other = Auditor(qualifications: [new RosterQualification("HIGG", new DateOnly(2026, 1, 1), new DateOnly(2028, 1, 1))]);

        Assert.False(Eligibility.Check(Case(), ends).Eligible);
        Assert.Contains("before the audit", Rule(Eligibility.Check(Case(), ends), "Qualified").Detail, StringComparison.Ordinal);
        Assert.Equal("No Sedex SMETA qualification", Rule(Eligibility.Check(Case(), other), "Qualified").Detail);
    }

    [Fact]
    public void A_renewed_qualification_counts_when_the_old_one_has_ended()
    {
        var renewed = Auditor(qualifications:
        [
            new RosterQualification(Scheme, new DateOnly(2025, 1, 1), new DateOnly(2026, 12, 31)),
            new RosterQualification(Scheme, new DateOnly(2027, 1, 1), new DateOnly(2028, 12, 31)),
        ]);

        Assert.True(Eligibility.Check(Case(), renewed).Eligible);
    }

    [Fact]
    public void Leave_on_any_audit_day_excludes_the_auditor()
    {
        var onLeave = Auditor(leave: [new RosterPeriod(FirstDay.AddDays(1), FirstDay.AddDays(3), "Annual leave")]);

        var rule = Rule(Eligibility.Check(Case(), onLeave), "Available");

        Assert.False(rule.Passed);
        Assert.Equal("Annual leave on these dates", rule.Detail);
    }

    [Fact]
    public void Another_audit_blocks_its_days_and_a_travel_day_on_each_side()
    {
        var auditor = Auditor();
        Booking Other(int from, int to) => new(Guid.NewGuid(), "AUD-2027-0007", auditor.Id, Guid.NewGuid(), FirstDay.AddDays(from), FirstDay.AddDays(to));

        // The audit runs on days 0 and 1. Day 2 is the travel day after it.
        Assert.False(Eligibility.Check(Case(24, Other(2, 3)), auditor).Eligible);
        Assert.False(Eligibility.Check(Case(24, Other(-3, -1)), auditor).Eligible);
        Assert.True(Eligibility.Check(Case(24, Other(3, 4)), auditor).Eligible);
        Assert.True(Eligibility.Check(Case(24, Other(-4, -2)), auditor).Eligible);
        Assert.Contains("AUD-2027-0007", Rule(Eligibility.Check(Case(24, Other(2, 3)), auditor), "Available").Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void An_external_auditor_must_have_declared_every_audit_day()
    {
        var silent = Auditor(external: true);
        var partly = Auditor(external: true, available: [new RosterPeriod(FirstDay, FirstDay, string.Empty)]);
        var free = Auditor(external: true, available: [new RosterPeriod(FirstDay.AddDays(-5), FirstDay.AddDays(5), string.Empty)]);

        Assert.Equal("Has not declared these dates", Rule(Eligibility.Check(Case(), silent), "Available").Detail);
        Assert.False(Eligibility.Check(Case(), partly).Eligible);
        Assert.True(Eligibility.Check(Case(), free).Eligible);
        Assert.Equal(8000m, Eligibility.Check(Case(), free).Fee);
    }

    [Fact]
    public void A_conflict_with_the_client_or_with_whoever_pays_excludes_the_auditor()
    {
        var withClient = Auditor(conflicts: [new RosterConflict(Company, "Former employer")]);
        var withPayer = Auditor(conflicts: [new RosterConflict(Payer, "Family tie")]);
        var elsewhere = Auditor(conflicts: [new RosterConflict(Guid.NewGuid(), "Former employer")]);

        Assert.Equal("Declared conflict: Former employer", Rule(Eligibility.Check(Case(), withClient), "No conflict").Detail);
        Assert.False(Eligibility.Check(Case(), withPayer).Eligible);
        Assert.True(Eligibility.Check(Case(), elsewhere).Eligible);
    }

    [Fact]
    public void An_auditor_cannot_return_to_the_same_client_within_the_rotation_period()
    {
        var auditor = Auditor();
        Booking At(Guid company, int monthsBefore) =>
            new(Guid.NewGuid(), "AUD-2026-0003", auditor.Id, company, FirstDay.AddMonths(-monthsBefore), FirstDay.AddMonths(-monthsBefore).AddDays(1));

        Assert.False(Eligibility.Check(Case(24, At(Company, 6)), auditor).Eligible);
        Assert.True(Eligibility.Check(Case(24, At(Company, 24)), auditor).Eligible);
        Assert.True(Eligibility.Check(Case(24, At(Guid.NewGuid(), 6)), auditor).Eligible);
        Assert.True(Eligibility.Check(Case(0, At(Company, 6)), auditor).Eligible);
    }

    [Fact]
    public void Someone_still_onboarding_is_not_eligible()
    {
        var rule = Rule(Eligibility.Check(Case(), Auditor(external: true, active: false)), "Onboarded");

        Assert.False(rule.Passed);
        Assert.Equal("Onboarding incomplete", rule.Detail);
    }

    [Fact]
    public void A_fee_for_the_whole_audit_is_not_multiplied_by_the_days()
    {
        var perAudit = Auditor(external: true, rate: 15000m, perAudit: true, available: [new RosterPeriod(FirstDay, FirstDay.AddDays(1), string.Empty)]);

        var result = Eligibility.Check(Case(), perAudit);

        Assert.Equal(15000m, result.Cost);
        Assert.Equal(15000m, result.Fee);
    }

    [Fact]
    public void The_eligible_come_first_and_nearer_speakers_of_the_language_rank_higher()
    {
        var near = Auditor();
        var nearNoTamil = Auditor(languages: ["English", "Hindi"]);
        var far = Auditor(at: (28.6139, 77.2090));
        var excluded = Auditor(conflicts: [new RosterConflict(Company, "Former employer")]);

        var ranked = Eligibility.Rank(Case(), [excluded, far, nearNoTamil, near]);

        Assert.Equal([near.Id, nearNoTamil.Id, far.Id, excluded.Id], ranked.Select(r => r.Auditor.Id));
        Assert.False(ranked[1].SpeaksLocal);
    }

    [Fact]
    public void Without_a_known_local_language_English_is_checked()
    {
        var site = Site with { State = "Gujarat" };
        var result = Eligibility.Check(Case() with { Site = site }, Auditor(languages: ["English"]));

        Assert.Null(result.LocalLanguage);
        Assert.True(result.SpeaksLocal);
    }

    [Fact]
    public void A_facility_without_a_map_position_has_no_distance()
    {
        var result = Eligibility.Check(Case() with { Site = Site with { Latitude = null, Longitude = null } }, Auditor());

        Assert.Null(result.DistanceKm);
        Assert.True(result.Eligible);
    }
}

public sealed class AuditAndOfferTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 5, 6, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2027, 1, 5);
    private static readonly Guid User = Guid.NewGuid();

    private static Audit NewAudit(int manDays = 2) => Audit.Create(
        Audit.NumberFor(2027, 1),
        new AuditSubject(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "SMETA", manDays),
        Now);

    [Fact]
    public void A_new_audit_waits_for_dates_and_has_a_four_digit_number()
    {
        var audit = NewAudit();

        Assert.Equal("AUD-2027-0001", audit.Number);
        Assert.Equal(AuditStatus.ReadyToSchedule, audit.Status);
        Assert.False(audit.HasDate);
        Assert.False(audit.IsSecret);
        Assert.False(audit.Assign(Guid.NewGuid(), Now));
    }

    [Fact]
    public void An_announced_date_keeps_no_range_and_may_be_confirmed_by_the_client()
    {
        var audit = NewAudit();

        var change = audit.SetDates(new AuditDates(CommunicationType.Announced, Today, Today.AddDays(30), Today.AddDays(9), true), User, Now);

        Assert.NotNull(change);
        Assert.Null(change.OldDay);
        Assert.Equal(Today.AddDays(9), audit.Schedule!.FirstDay);
        Assert.Null(audit.WindowFrom);
        Assert.True(audit.ClientConfirmed);
        Assert.False(audit.IsSecret);
        Assert.Equal(Today.AddDays(10), audit.LastDayFrom(audit.Schedule.FirstDay));
    }

    [Theory]
    [InlineData(CommunicationType.SemiAnnounced)]
    [InlineData(CommunicationType.Unannounced)]
    public void A_secret_date_needs_a_range_that_holds_it_and_is_never_client_confirmed(CommunicationType communication)
    {
        var audit = NewAudit();

        Assert.Null(audit.SetDates(new AuditDates(communication, null, null, Today.AddDays(9), false), User, Now));
        Assert.Null(audit.SetDates(new AuditDates(communication, Today.AddDays(10), Today.AddDays(20), Today.AddDays(9), false), User, Now));
        Assert.False(audit.HasDate);

        Assert.NotNull(audit.SetDates(new AuditDates(communication, Today.AddDays(5), Today.AddDays(20), Today.AddDays(9), true), User, Now));
        Assert.True(audit.IsSecret);
        Assert.False(audit.ClientConfirmed);
        Assert.Equal(Today.AddDays(5), audit.WindowFrom);
    }

    [Fact]
    public void Changing_the_date_records_the_old_and_the_new_day()
    {
        var audit = NewAudit();
        audit.SetDates(new AuditDates(CommunicationType.Announced, null, null, Today.AddDays(9), false), User, Now);

        var change = audit.SetDates(new AuditDates(CommunicationType.Announced, null, null, Today.AddDays(12), false), User, Now);

        Assert.Equal(Today.AddDays(9), change!.OldDay);
        Assert.Equal(Today.AddDays(12), change.NewDay);
    }

    [Fact]
    public void An_assigned_audit_is_scheduled_and_its_dates_are_fixed_until_the_auditor_is_removed()
    {
        var audit = NewAudit();
        var auditor = Guid.NewGuid();
        audit.SetDates(new AuditDates(CommunicationType.Announced, null, null, Today.AddDays(9), false), User, Now);

        Assert.True(audit.Assign(auditor, Now));
        Assert.Equal(AuditStatus.Scheduled, audit.Status);
        Assert.False(audit.Assign(Guid.NewGuid(), Now));
        Assert.Null(audit.SetDates(new AuditDates(CommunicationType.Announced, null, null, Today.AddDays(12), false), User, Now));

        Assert.True(audit.Unassign(Now));
        Assert.Equal(AuditStatus.ReadyToSchedule, audit.Status);
        Assert.Null(audit.AuditorId);
        Assert.False(audit.Unassign(Now));
    }

    [Fact]
    public void An_offer_waits_until_it_is_answered_and_can_be_answered_once()
    {
        var offer = Offer.Create(Offer.NumberFor(7), Guid.NewGuid(), Guid.NewGuid(), 8000m, 48, ["WhatsApp", "Email", "Fax"], "  Please confirm  ", User, Today, Now);

        Assert.Equal("OF-0007", offer.Number);
        Assert.Equal(Now.AddHours(48), offer.ExpiresAt);
        Assert.Equal("Please confirm", offer.Note);
        Assert.Equal(["Email", "WhatsApp"], offer.SentBy);

        Assert.True(offer.Accept("Phone", Now));
        Assert.Equal(OfferStatus.Accepted, offer.Status);
        Assert.False(offer.Decline("Phone", "Too far", Now));
    }

    [Fact]
    public void An_offer_expires_only_after_its_reply_time()
    {
        var offer = Offer.Create("OF-0001", Guid.NewGuid(), Guid.NewGuid(), 0m, 24, ["In-app"], null, User, Today, Now);

        Assert.False(offer.ExpireIfDue(Now.AddHours(23)));
        Assert.True(offer.ExpireIfDue(Now.AddHours(24)));
        Assert.Equal(OfferStatus.Expired, offer.Status);
        Assert.False(offer.Withdraw(null, Now));
    }

    [Fact]
    public void An_accepted_offer_can_be_withdrawn_with_a_reason_when_the_auditor_is_removed()
    {
        var offer = Offer.Create("OF-0002", Guid.NewGuid(), Guid.NewGuid(), 9000m, 48, ["In-app"], null, User, Today, Now);
        Assert.True(offer.Accept("Phone", Now));

        Assert.True(offer.Withdraw("Fell ill", Now));
        Assert.Equal(OfferStatus.Withdrawn, offer.Status);
        Assert.Equal("Fell ill", offer.Reason);
    }

    [Fact]
    public void Only_those_allowed_to_know_a_secret_date_see_it_or_set_it()
    {
        var reviewer = new SchedulingRights(true, false, true, false, false, false);
        var operations = new SchedulingRights(true, true, true, true, true, true);
        var admin = new SchedulingRights(true, false, false, false, false, false);
        Audit With(CommunicationType communication)
        {
            var audit = NewAudit();
            audit.SetDates(new AuditDates(communication, Today, Today.AddDays(30), Today.AddDays(9), false), User, Now);
            return audit;
        }

        Assert.True(admin.SeesDateOf(With(CommunicationType.Announced)));
        Assert.False(admin.SeesDateOf(With(CommunicationType.SemiAnnounced)));
        Assert.True(reviewer.SeesDateOf(With(CommunicationType.SemiAnnounced)));
        Assert.False(reviewer.SeesDateOf(With(CommunicationType.Unannounced)));
        Assert.True(operations.SeesDateOf(With(CommunicationType.Unannounced)));
        Assert.True(operations.MaySet(CommunicationType.Unannounced));
        Assert.False(reviewer.MaySet(CommunicationType.Announced));

        var sealedView = SchedulingReader.DateView(With(CommunicationType.Unannounced), admin);
        Assert.True(sealedView is { Set: true, Sealed: true, FirstDay: null, LastDay: null, WindowFrom: null });
        var semiView = SchedulingReader.DateView(With(CommunicationType.SemiAnnounced), admin);
        Assert.True(semiView is { Sealed: true, FirstDay: null } && semiView.WindowFrom == Today);
        Assert.Equal(Today.AddDays(9), SchedulingReader.DateView(With(CommunicationType.Unannounced), operations).FirstDay);
    }
}
