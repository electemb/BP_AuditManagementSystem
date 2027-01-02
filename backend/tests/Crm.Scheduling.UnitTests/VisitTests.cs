using Crm.Scheduling.Application;
using Crm.Scheduling.Domain;

namespace Crm.Scheduling.UnitTests;

public sealed class VisitTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 10, 4, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FirstDay = new(2027, 3, 10);
    private static readonly GeoPoint Pin = new(11.1085, 77.3411);
    private static readonly Guid Auditor = Guid.NewGuid();
    private static readonly Guid User = Guid.NewGuid();

    private static Audit Booked(CommunicationType communication = CommunicationType.Unannounced)
    {
        var audit = Audit.Create(
            "AUD-2027-0001",
            new AuditSubject(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "SMETA", 2),
            Now);
        var secret = communication != CommunicationType.Announced;
        Assert.NotNull(audit.SetDates(
            new AuditDates(communication, secret ? FirstDay.AddDays(-3) : null, secret ? FirstDay.AddDays(5) : null, FirstDay, false), User, Now));
        Assert.True(audit.Assign(Auditor, Now));
        return audit;
    }

    [Theory]
    [InlineData(11.1085, 77.3411, 0)]
    [InlineData(11.1185, 77.3411, 1113)]
    [InlineData(11.1085, 77.3511, 1092)]
    public void Distance_is_measured_in_metres_from_the_pin(double latitude, double longitude, int metres) =>
        Assert.Equal(metres, Pin.MetresTo(new GeoPoint(latitude, longitude)));

    [Fact]
    public void A_check_in_is_flagged_only_beyond_the_allowed_distance()
    {
        Visit At(int? metres) => Visit.ByPhone(Guid.NewGuid(), Auditor, new VisitPosition(Pin, metres), User, Now);

        Assert.Equal("Within", VisitReader.StateOf(At(500), 500));
        Assert.Equal("Outside", VisitReader.StateOf(At(501), 500));
        Assert.Equal("Within", VisitReader.StateOf(At(501), 800));
        Assert.Equal("NoPin", VisitReader.StateOf(At(null), 500));
        Assert.Equal("Pending", VisitReader.StateOf(null, 500));

        var manual = Visit.ConfirmedByOffice(Guid.NewGuid(), Auditor, Now, "Called the site", User, Now);
        Assert.Equal("Manual", VisitReader.StateOf(manual, 500));
        Assert.False(manual.IsOutside(500));
    }

    [Fact]
    public void Arriving_opens_a_secret_date_and_leaving_ends_fieldwork()
    {
        var audit = Booked();
        var office = new SchedulingRights(true, false, false, false, false, false);
        Assert.False(office.SeesDateOf(audit));
        Assert.False(audit.FinishFieldwork(Now));

        Assert.True(audit.Arrive(Now));
        Assert.Equal(AuditStatus.InProgress, audit.Status);
        Assert.True(office.SeesDateOf(audit));
        Assert.False(audit.Arrive(Now));
        Assert.False(audit.Unassign(Now));

        Assert.True(audit.FinishFieldwork(Now));
        Assert.Equal(AuditStatus.FieldworkDone, audit.Status);
        Assert.True(office.SeesDateOf(audit));
        Assert.False(audit.FinishFieldwork(Now));
    }

    [Fact]
    public void A_visit_confirmed_by_the_office_moves_the_audit_to_the_day_of_arrival()
    {
        var audit = Booked(CommunicationType.Announced);
        Assert.True(audit.ArriveOn(FirstDay.AddDays(-1), User, Now, out var change));
        Assert.NotNull(change);
        Assert.Equal((FirstDay, FirstDay.AddDays(-1)), (change.OldDay, change.NewDay));
        Assert.Equal(FirstDay.AddDays(-1), audit.Schedule!.FirstDay);

        // The planned day needs no change, and an audit without an auditor cannot be visited.
        Assert.True(Booked().ArriveOn(FirstDay, User, Now, out var none));
        Assert.Null(none);
        var open = Booked();
        open.Unassign(Now);
        Assert.False(open.ArriveOn(FirstDay, User, Now, out _));
        Assert.False(open.Arrive(Now));
    }

    [Fact]
    public void A_visit_ends_once_and_counts_its_days_where_the_business_is()
    {
        var visit = Visit.ByPhone(Guid.NewGuid(), Auditor, new VisitPosition(Pin, 40), User, Now);
        Assert.True(visit.OnSite);
        Assert.Null(visit.DaysOnSite(SchedulingAccess.BusinessOffset));

        // 20:00 UTC is already the next day in India.
        Assert.True(visit.CheckOut(new VisitPosition(Pin, 12), User, Now.AddHours(16)));
        Assert.Equal(2, visit.DaysOnSite(SchedulingAccess.BusinessOffset));
        Assert.False(visit.CheckOut(new VisitPosition(Pin, 12), User, Now.AddHours(17)));
        Assert.False(visit.CheckOutByOffice("Phone was dead", User, Now.AddHours(17)));
    }

    [Fact]
    public void An_expense_is_decided_once_and_keeps_travel_details_only_for_travel()
    {
        Expense Claim(ExpenseType type) => Expense.Submit(
            Expense.NumberFor(7), Guid.NewGuid(), Auditor, new ExpenseDetails(type, FirstDay, 450m, "Lunch", "Coimbatore", "Tiruppur", 54.5m),
            Guid.NewGuid(), "receipt.pdf", Now);

        var food = Claim(ExpenseType.Food);
        Assert.Equal(("EX-0007", ExpenseStatus.Submitted), (food.Number, food.Status));
        Assert.Null(food.From);
        Assert.Null(food.Kilometres);
        Assert.Equal(("Coimbatore", 54.5m), (Claim(ExpenseType.Travel).From, Claim(ExpenseType.Travel).Kilometres));

        Assert.True(food.Reject("No bill", User, Now));
        Assert.Equal((ExpenseStatus.Rejected, "No bill"), (food.Status, food.Reason));
        Assert.False(food.Approve(User, Now));

        var travel = Claim(ExpenseType.Travel);
        Assert.True(travel.Approve(User, Now));
        Assert.False(travel.Reject("Late", User, Now));
    }

    [Fact]
    public void A_booked_audit_moves_and_keeps_its_auditor_and_its_history()
    {
        var audit = Booked(CommunicationType.Announced);
        var terms = new AuditChangeTerms("Client", 2500m, "Peak season");

        var change = audit.Reschedule(new AuditDates(CommunicationType.Announced, null, null, FirstDay.AddDays(7), true), terms, User, Now);

        Assert.Equal((FirstDay, FirstDay.AddDays(7)), (change!.OldDay!.Value, change.NewDay));
        Assert.Equal((AuditStatus.Scheduled, Auditor), (audit.Status, audit.AuditorId!.Value));
        Assert.Equal([AuditEventKind.ReadyToSchedule, AuditEventKind.Scheduled, AuditEventKind.Rescheduled], audit.History.Select(e => e.Kind));
        Assert.Equal(("Client", 2500m, "Peak season"), (audit.History[2].RequestedBy, audit.History[2].Charge!.Value, audit.History[2].Detail));

        // A first day outside the range is refused and leaves no trace.
        Assert.Null(audit.Reschedule(new AuditDates(CommunicationType.Unannounced, FirstDay, FirstDay.AddDays(2), FirstDay.AddDays(3), false), terms, User, Now));
        Assert.Equal(3, audit.History.Count);

        audit.Unassign(Now);
        Assert.Null(audit.Reschedule(new AuditDates(CommunicationType.Announced, null, null, FirstDay, true), terms, User, Now));
    }

    [Fact]
    public void An_audit_can_be_cancelled_only_before_the_auditor_arrives()
    {
        var terms = new AuditChangeTerms("Scheme", null, "Scheme withdrawn");
        var booked = Booked();
        Assert.True(booked.Cancel(terms, Now));
        Assert.Equal(AuditStatus.Cancelled, booked.Status);
        Assert.False(booked.Cancel(terms, Now));
        Assert.False(booked.Arrive(Now));

        var started = Booked();
        Assert.True(started.Arrive(Now));
        Assert.False(started.Cancel(terms, Now));
    }

    [Fact]
    public void The_calendar_never_marks_the_exact_days_of_a_sealed_audit()
    {
        var admin = new SchedulingRights(true, false, false, false, false, false);
        var operations = new SchedulingRights(true, true, true, true, true, true);
        Audit[] semi = [Booked(CommunicationType.SemiAnnounced)];

        var busy = Assert.Single(CalendarService.BusyFor(Auditor, semi, admin));
        Assert.Equal((FirstDay.AddDays(-3), FirstDay.AddDays(5)), (busy.From, busy.To));
        Assert.Empty(CalendarService.BusyFor(Auditor, semi, operations));
        Assert.Empty(CalendarService.BusyFor(Auditor, [Booked(CommunicationType.Unannounced)], admin));
        Assert.Empty(CalendarService.BusyFor(Guid.NewGuid(), semi, admin));
    }

    [Fact]
    public void A_review_follows_fieldwork_and_can_be_sent_again_after_a_return()
    {
        var audit = Booked();
        Assert.False(audit.SendForReview("Suresh", Now));
        audit.Arrive(Now);
        audit.FinishFieldwork(Now);
        Assert.True(audit.SendForReview("Suresh", Now));
        Assert.True(audit.DateIsOpen);
        Assert.False(audit.SendForReview("Suresh", Now));
        Assert.True(audit.ReturnFromReview("Attach the evidence", Now));
        Assert.True(audit is { Status: AuditStatus.Returned, AwaitsSubmission: true, DateIsOpen: true, CanCancel: false });
        Assert.False(audit.ReturnFromReview("Again", Now));

        var review = new AuditReview(audit.Id, new ReviewSubmission(User, " ", Guid.NewGuid(), "draft.pdf"), Auditor, Now);
        Assert.Null(review.Note);
        Assert.False(review.SendAgain(new ReviewSubmission(User, null, null, null), Auditor, Now));
        Assert.True(review.Return("Attach the evidence", User, Now));
        Assert.False(review.Approve(null, User, Now));
        Assert.True(review.SendAgain(new ReviewSubmission(User, null, null, null), Auditor, Now));
        Assert.True(review is { Status: ReviewStatus.InReview, TimesReturned: 1, DraftFileId: null, Comments: null });
        Assert.True(review.Approve(null, User, Now));
    }

    [Theory]
    [InlineData(4, 2, 3)]
    [InlineData(3, 1, 2)]
    [InlineData(1, 0, 0)]
    [InlineData(0, 0, 0)]
    public void A_submission_and_a_release_fit_schemes_with_any_number_of_stages(int count, int afterSubmission, int afterRelease)
    {
        var stages = Enumerable.Range(1, count).Select(i => $"Stage {i}").ToList();
        var day = new DateOnly(2027, 3, 1);
        var record = new PortalRecord(Guid.NewGuid(), " ZAA1 ", "https://www.sedex.com", stages, day, User, Now);
        Assert.False(record.Release(ReleaseMethod.PortalNotice, day, null, stages, day, User, Now));
        Assert.True(record.Submit(day, stages, day, User, Now));
        Assert.Equal(afterSubmission, record.Stage);
        Assert.False(record.Submit(day, stages, day, User, Now));
        Assert.False(record.Release(ReleaseMethod.SecureLink, day, null, stages, day, User, Now));
        Assert.True(record.Release(ReleaseMethod.PortalNotice, day, null, stages, day, User, Now));
        Assert.Equal((afterRelease, count), (record.Stage, record.Steps.Count));
        Assert.False(record.IssueReportLink("hash", User, Now));
    }

    [Fact]
    public void An_audit_is_submitted_after_an_approved_review_or_without_one_when_none_is_needed()
    {
        var audit = Booked();
        audit.Arrive(Now);
        Assert.False(audit.CanSubmitOnPortal(reviewNeeded: false, reviewApproved: false));
        audit.FinishFieldwork(Now);
        Assert.False(audit.CanSubmitOnPortal(reviewNeeded: true, reviewApproved: false));
        Assert.True(audit.CanSubmitOnPortal(reviewNeeded: false, reviewApproved: false));
        audit.SendForReview("Suresh", Now);
        Assert.False(audit.CanSubmitOnPortal(reviewNeeded: false, reviewApproved: false));
        Assert.True(audit.CanSubmitOnPortal(reviewNeeded: true, reviewApproved: true));
        Assert.False(audit.ReleaseReport("By portal notice", Now));
        audit.SubmitOnPortal("ZAA1", Now);
        Assert.False(audit.CanSubmitOnPortal(reviewNeeded: true, reviewApproved: true));
        Assert.True(audit.ReleaseReport("By portal notice", Now));
        Assert.True(audit is { IsReleased: true, DateIsOpen: true, CanCancel: false });

        // Only the first finding moves the audit. Closing is final.
        audit.OpenFindings(Now);
        audit.OpenFindings(Now);
        Assert.True(audit is { Status: AuditStatus.FindingsOpen, IsReleased: true, CanClose: true });
        Assert.Single(audit.History, e => e.Kind == AuditEventKind.FindingsOpen);
        Assert.True(audit.Close("All findings closed", Now));
        Assert.False(audit.Close("All findings closed", Now));
        audit.OpenFindings(Now);
        Assert.True(audit is { Status: AuditStatus.Closed, IsReleased: true, CanClose: false, CanCancel: false });
    }

    [Fact]
    public void A_finding_follows_the_portal_and_is_overdue_after_its_due_date()
    {
        var due = new DateOnly(2027, 3, 1);
        var finding = new Finding(Guid.NewGuid(), Finding.NumberFor(7), new FindingContent(" ZAA1/1 ", "Exit blocked", "Major", due), due.AddDays(-60), User, Now);
        Assert.Equal(("FD-0007", "ZAA1/1"), (finding.Number, finding.Reference));
        Assert.False(finding.IsOverdue(due));
        Assert.True(finding.IsOverdue(due.AddDays(1)));
        Assert.False(finding.MoveTo(FindingStatus.Open, due, User, Now));
        Assert.True(finding.MoveTo(FindingStatus.Submitted, due, User, Now));
        Assert.False(finding.MoveTo(FindingStatus.Submitted, due, User, Now));
        Assert.True(finding.IsOverdue(due.AddDays(1)));
        Assert.True(finding.MoveTo(FindingStatus.Closed, due, User, Now));
        Assert.Equal(due, finding.ClosedOn);
        Assert.False(finding.IsOverdue(due.AddDays(1)));
        Assert.True(finding.MoveTo(FindingStatus.Open, due, User, Now));
        Assert.Null(finding.ClosedOn);
    }

    [Theory]
    [InlineData("https://www.sedex.com/audits/1", true)]
    [InlineData("www.sedex.com", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("https://me:secret@www.sedex.com", false)]
    [InlineData(null, false)]
    public void A_portal_link_is_a_web_address_without_a_password(string? link, bool valid) => Assert.Equal(valid, PortalRecord.IsLink(link));
}
