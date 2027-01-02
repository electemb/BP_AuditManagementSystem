using Crm.Clients.Domain.Enrollments;

namespace Crm.Clients.UnitTests;

public class EnrollmentRulesTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2027, 1, 15);
    private static readonly Guid Staff = Guid.NewGuid();
    private static readonly Guid Company = Guid.NewGuid();

    [Fact]
    public void An_enrollment_starts_as_a_draft_and_is_submitted_once()
    {
        var enrollment = Draft();
        Assert.Equal(EnrollmentStatus.Draft, enrollment.Status);
        Assert.Null(enrollment.SubmittedOn);
        Assert.Equal("SMETA", enrollment.SchemeCode);

        Assert.True(enrollment.Submit(Staff, Today, Now));
        Assert.Equal(EnrollmentStatus.Submitted, enrollment.Status);
        Assert.Equal(Today, enrollment.SubmittedOn);
        Assert.False(enrollment.Submit(Staff, Today, Now));
        Assert.Equal([EnrollmentStatus.Draft, EnrollmentStatus.Submitted], enrollment.History.Select(h => h.To));
    }

    [Fact]
    public void A_hold_keeps_the_reason_and_resuming_returns_to_where_it_stopped()
    {
        var enrollment = Draft();
        enrollment.Submit(Staff, Today, Now);

        Assert.True(enrollment.PutOnHold(" Waiting for the permit ", Staff, Now));
        Assert.Equal(EnrollmentStatus.OnHold, enrollment.Status);
        Assert.Equal("Waiting for the permit", enrollment.HoldReason);
        Assert.Equal("Waiting for the permit", enrollment.History[^1].Reason);
        Assert.False(enrollment.PutOnHold("Again", Staff, Now));
        Assert.False(enrollment.IsLocked);

        Assert.True(enrollment.Resume(Staff, Now));
        Assert.Equal(EnrollmentStatus.Submitted, enrollment.Status);
        Assert.Null(enrollment.HoldReason);
        Assert.False(enrollment.Resume(Staff, Now));
    }

    [Fact]
    public void Before_research_the_facility_scheme_and_payer_can_still_change()
    {
        var enrollment = Draft();
        var otherFacility = Guid.NewGuid();

        Assert.True(enrollment.Update(Details(otherFacility, "higg") with { ScopeNotes = " Two shifts " }, Now));
        Assert.Equal(otherFacility, enrollment.FacilityId);
        Assert.Equal("HIGG", enrollment.SchemeCode);
        Assert.Equal("Two shifts", enrollment.ScopeNotes);
    }

    [Theory]
    [InlineData(-1, EnrollmentLinkState.Open)]
    [InlineData(0, EnrollmentLinkState.Expired)]
    [InlineData(1, EnrollmentLinkState.Expired)]
    public void A_link_stops_working_on_its_expiry(int hoursAfterExpiry, EnrollmentLinkState expected)
    {
        var link = new EnrollmentLink("hash", " Priya Raman ", "priya@northloom.example", "smeta", 7, Staff, Now);
        Assert.Equal("Priya Raman", link.ContactName);
        Assert.Equal("SMETA", link.SchemeCode);
        Assert.Equal(expected, link.StateAt(Now.AddDays(7).AddHours(hoursAfterExpiry)));
    }

    [Fact]
    public void A_used_link_stays_used()
    {
        var link = new EnrollmentLink("hash", "Priya Raman", "priya@northloom.example", "SMETA", 3, Staff, Now);
        link.MarkUsed(Guid.NewGuid(), Now.AddHours(1));
        Assert.Equal(EnrollmentLinkState.Used, link.StateAt(Now.AddHours(2)));
        Assert.Equal(EnrollmentLinkState.Used, link.StateAt(Now.AddDays(30)));
    }

    [Fact]
    public void A_long_device_description_is_cut_to_fit()
    {
        var consent = new ConsentRecord(
            Company, Guid.NewGuid(), " Priya Raman ", ConsentPurpose.AuditServices, "v2.1", "Signed form",
            new ConsentOrigin("203.0.113.9", new string('a', 900)), Staff, Now);
        Assert.Equal("Priya Raman", consent.SubjectName);
        Assert.Equal(400, consent.UserAgent!.Length);
    }

    private static EnrollmentDetails Details(Guid facilityId, string scheme) =>
        new(facilityId, scheme, Company, Staff, EnrollmentSource.ExistingClient, null);

    private static Enrollment Draft() =>
        Enrollment.Create("ENR-2027-0001", Company, Details(Guid.NewGuid(), "smeta"), EnrollmentPlan.None, null, Staff, Now);
}
