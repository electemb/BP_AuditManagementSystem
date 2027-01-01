using Crm.Clients.Domain.Companies;
using Crm.Clients.Domain.Enrollments;
using Crm.Clients.Domain.Research;

namespace Crm.Clients.UnitTests;

public class ResearchRulesTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2027, 1, 15);
    private static readonly Guid Operations = Guid.NewGuid();
    private static readonly Guid Reviewer = Guid.NewGuid();

    [Fact]
    public void A_new_file_has_six_empty_checks_and_takes_the_enrollment_number()
    {
        var file = Started();

        Assert.Equal("RS-2027-0031", file.Number);
        Assert.Equal(6, file.Checks.Count);
        Assert.Equal(0, file.ChecksDone);
        Assert.Equal(RiskLevel.Pending, file.Risk);
        Assert.Equal(ResearchStatus.Open, file.Status);
    }

    [Fact]
    public void The_risk_rating_is_set_by_the_most_serious_finding()
    {
        var file = Started();
        Record(file, ResearchCategory.LitigationSearch, Severity.Low);
        Assert.Equal(RiskLevel.Pending, file.Risk);

        Record(file, ResearchCategory.MediaAndNgoReports, Severity.Medium);
        Assert.Equal(RiskLevel.Medium, file.Risk);

        Record(file, ResearchCategory.PollutionBoardNotices, Severity.High);
        Assert.Equal(RiskLevel.High, file.Risk);

        // A check can be corrected while the file is open.
        Record(file, ResearchCategory.PollutionBoardNotices, Severity.None);
        Record(file, ResearchCategory.MediaAndNgoReports, Severity.Low);
        RecordRest(file, Severity.None);
        Assert.Equal(RiskLevel.Low, file.Risk);
        Assert.Equal(6, file.ChecksDone);
    }

    [Fact]
    public void A_decision_needs_all_six_checks()
    {
        var file = Started();
        Record(file, ResearchCategory.LitigationSearch, Severity.None);

        Assert.Equal(DecisionOutcome.Refused, file.Decide(ResearchDecision.Go, null, null, Operations, Today, Now));
        Assert.Equal(ResearchStatus.Open, file.Status);
        Assert.Null(file.Decision);
    }

    [Fact]
    public void Without_a_high_finding_the_decision_is_final_and_the_checks_are_closed()
    {
        var file = Started();
        RecordRest(file, Severity.Low);

        Assert.Equal(DecisionOutcome.Final, file.Decide(ResearchDecision.GoWithConditions, " Closure letter first ", "ignored", Operations, Today, Now));

        Assert.Equal(ResearchStatus.Decided, file.Status);
        Assert.Equal("Closure letter first", file.Conditions);
        Assert.Null(file.Reason);
        Assert.Equal(Today, file.DecidedOn);
        Assert.Equal(Operations, file.RecordedBy);
        Assert.Null(file.ApprovedBy);
        Assert.False(Record(file, ResearchCategory.LitigationSearch, Severity.High));
        Assert.Equal(DecisionOutcome.Refused, file.Decide(ResearchDecision.NoGo, null, "Changed my mind", Operations, Today, Now));
    }

    [Fact]
    public void A_high_finding_sends_the_decision_to_the_reviewer_who_may_decide_differently()
    {
        var file = Started();
        Record(file, ResearchCategory.PollutionBoardNotices, Severity.High);
        RecordRest(file, Severity.None);

        Assert.Equal(DecisionOutcome.SentForApproval, file.Decide(ResearchDecision.Go, null, null, Operations, Today, Now));
        Assert.Equal(ResearchStatus.AwaitingApproval, file.Status);
        Assert.Equal(ResearchDecision.Go, file.Decision);
        Assert.Null(file.DecidedOn);
        Assert.False(Record(file, ResearchCategory.LitigationSearch, Severity.Low));

        Assert.Equal(DecisionOutcome.Final, file.Approve(ResearchDecision.NoGo, null, "Active closure order", Reviewer, Today, Now));
        Assert.Equal(ResearchStatus.Decided, file.Status);
        Assert.Equal(ResearchDecision.NoGo, file.Decision);
        Assert.Equal("Active closure order", file.Reason);
        Assert.Equal(Operations, file.RecordedBy);
        Assert.Equal(Reviewer, file.ApprovedBy);
        Assert.Equal(DecisionOutcome.Refused, file.Approve(ResearchDecision.Go, null, null, Reviewer, Today, Now));
    }

    [Fact]
    public void The_reviewer_can_return_the_file_and_operations_can_then_change_the_checks()
    {
        var file = Started();
        Assert.False(file.Return("Too early", Now));
        Record(file, ResearchCategory.PollutionBoardNotices, Severity.High);
        RecordRest(file, Severity.None);
        file.Decide(ResearchDecision.Go, null, null, Operations, Today, Now);

        Assert.True(file.Return(" Attach the board's reply ", Now));

        Assert.Equal(ResearchStatus.Open, file.Status);
        Assert.Null(file.Decision);
        Assert.Equal("Attach the board's reply", file.ReturnReason);
        Assert.True(Record(file, ResearchCategory.PollutionBoardNotices, Severity.Medium));
        Assert.Equal(DecisionOutcome.Final, file.Decide(ResearchDecision.Go, null, null, Operations, Today, Now));
        Assert.Null(file.ReturnReason);
    }

    [Fact]
    public void Research_is_too_old_twelve_months_after_the_decision()
    {
        var file = Started();
        RecordRest(file, Severity.None);
        Assert.False(file.IsOlderThanAllowed(Today.AddYears(5)));
        file.Decide(ResearchDecision.Go, null, null, Operations, Today, Now);

        Assert.False(file.IsOlderThanAllowed(Today.AddMonths(12)));
        Assert.True(file.IsOlderThanAllowed(Today.AddMonths(12).AddDays(1)));
    }

    [Fact]
    public void A_check_keeps_its_document_when_it_is_corrected_without_a_new_one()
    {
        var file = Started();
        var document = new CheckFile(Guid.NewGuid(), "notice.pdf");
        file.RecordCheck(ResearchCategory.LitigationSearch, new CheckDetails(" https://ecourts.example ", Today, " Nothing found ", Severity.None), document, Operations, Now);
        file.RecordCheck(ResearchCategory.LitigationSearch, new CheckDetails("Court register", Today, "One old case", Severity.Low), null, Operations, Now);

        var check = file.CheckFor(ResearchCategory.LitigationSearch);
        Assert.Equal(document.FileId, check.FileId);
        Assert.Equal("Court register", check.Source);
        Assert.Equal(Severity.Low, check.Severity);
    }

    [Fact]
    public void Research_starts_only_on_a_submitted_enrollment_and_its_decision_closes_it()
    {
        var enrollment = Enrollment.Create(
            "ENR-2027-0031", Guid.NewGuid(), new EnrollmentDetails(Guid.NewGuid(), "SMETA", Guid.NewGuid(), null, EnrollmentSource.Lead, null),
            EnrollmentPlan.None, null, Operations, Now);
        Assert.False(enrollment.StartResearch(Operations, Now));
        Assert.False(enrollment.Decide(true, null, Operations, Now));

        enrollment.Submit(Operations, Today, Now);
        Assert.True(enrollment.StartResearch(Operations, Now));
        Assert.Equal(EnrollmentStatus.UnderResearch, enrollment.Status);
        Assert.True(enrollment.IsLocked);
        Assert.False(enrollment.StartResearch(Operations, Now));

        Assert.True(enrollment.Decide(false, " Active closure order ", Reviewer, Now));
        Assert.Equal(EnrollmentStatus.Rejected, enrollment.Status);
        Assert.Equal("Active closure order", enrollment.History[^1].Reason);
        Assert.False(enrollment.CanBePutOnHold);
    }

    private static ResearchFile Started() => ResearchFile.Start("ENR-2027-0031", Guid.NewGuid(), Guid.NewGuid(), Operations, Now);

    private static bool Record(ResearchFile file, ResearchCategory category, Severity severity) =>
        file.RecordCheck(category, new CheckDetails("https://source.example", Today, "Finding", severity), null, Operations, Now);

    private static void RecordRest(ResearchFile file, Severity severity)
    {
        foreach (var check in file.Checks.Where(c => !c.IsDone).ToList())
        {
            Record(file, check.Category, severity);
        }
    }
}
