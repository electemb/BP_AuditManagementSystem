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
}
