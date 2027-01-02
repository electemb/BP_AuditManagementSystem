using System.Net;
using System.Net.Http.Json;
using Crm.Auditors.Contracts;
using Crm.Identity.Contracts;
using Crm.Infrastructure.Common.Persistence;
using Crm.Scheduling.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Crm.IntegrationTests.ApiClient;
using ReasonRequest = Crm.Scheduling.Contracts.ReasonRequest;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuditsTests(CrmApiFactory factory)
{
    private static readonly DateOnly Today = QuotationsTests.Today;
    private const string Audits = $"{Api}/audits";

    [Fact]
    public async Task A_booked_audit_is_moved_and_its_secret_date_stays_sealed()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var first = Today.AddDays(20);
        var (auditId, auditor, record) = await VisitsTests.BookedAsync(factory, "UTR-AUDIT-1", new SetDatesRequest("Announced", null, null, first, true));
        var url = $"{Audits}/{auditId}";

        // The list is for the office. Finance does not work with schedules, and an auditor sees only their own work.
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.GetAsync(Audits)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.GetAsync(Audits)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.GetAsync($"{Audits}/calendar")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await operations.GetAsync($"{Audits}/{Guid.NewGuid()}")).StatusCode);
        var list = await (await sales.GetAsync(Audits)).ReadAsync<AuditListResponse>();
        Assert.False(list.CanUpdate);
        var row = list.Items.Single(a => a.AuditId == auditId);
        Assert.Equal(("Scheduled", record.FullName, first), (row.Status, row.AuditorName, row.Date.FirstDay!.Value));

        // Each role sees the linked records it can open.
        var seen = await (await operations.GetAsync(url)).ReadAsync<AuditDetail>();
        Assert.Equal(["ReadyToSchedule", "Scheduled"], seen.History.Select(h => h.Kind));
        Assert.Equal($"Accepted by {record.FullName}", seen.History[1].Detail);
        Assert.True(seen.Links is { Enrollment: not null, Quotation: not null, Proforma: { Status: "Paid" }, Invoice: null });
        Assert.True(seen.Can is { Allocate: false, Reschedule: true, Reassign: true, Cancel: true, SetSecretDates: true });
        Assert.NotNull(seen.Research);
        Assert.Equal("Accepted", Assert.Single(seen.Offers!).Status);
        Assert.True(seen.Facility.Workers > 0);
        Assert.Contains("XX", seen.Facility.Contact!.Phone, StringComparison.Ordinal);
        var forSales = await (await sales.GetAsync(url)).ReadAsync<AuditDetail>();
        Assert.Null(forSales.Offers);
        Assert.Null(forSales.Research);
        Assert.Null(forSales.Edit);
        Assert.True(forSales.Can is { Allocate: false, Reschedule: false, Reassign: false, Cancel: false });

        // Only Operations move it, with who asked and why.
        var start = Today.AddDays(30);
        var secret = new SetDatesRequest("Unannounced", Today.AddDays(28), Today.AddDays(40), start, false);
        var move = new RescheduleRequest(secret, "Client", 2500, "Peak season until the 29th");
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync($"{url}/reschedule", move)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsJsonAsync($"{url}/reschedule", move)).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsJsonAsync($"{url}/reschedule", new RescheduleRequest(new SetDatesRequest("Announced", null, null, null, false), "Nobody", -1, " ")),
            "FirstDay", "RequestedBy", "Charge", "Reason");
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsJsonAsync($"{url}/reschedule", move with { Dates = null }), "Dates");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsJsonAsync($"{url}/reschedule", move with { Dates = new SetDatesRequest("Announced", null, null, Today.AddDays(-1), false) }), "FirstDay");

        var moved = await (await operations.PostAsJsonAsync($"{url}/reschedule", move)).ReadAsync<RescheduleResponse>();
        Assert.True(moved.AuditorKept);
        var onList = (await (await sales.GetAsync(Audits)).ReadAsync<AuditListResponse>()).Items.Single(a => a.AuditId == auditId);
        Assert.Equal((1, Today), (onList.TimesRescheduled, onList.OpenedOn));
        Assert.Equal(("Scheduled", 1, start), (moved.Audit.Status, moved.Audit.TimesRescheduled, moved.Audit.Date.FirstDay!.Value));
        var step = moved.Audit.History[^1];
        Assert.Equal(("Rescheduled", "Client", 2500m, "Peak season until the 29th"), (step.Kind, step.RequestedBy, step.Charge!.Value, step.Detail));

        // The new day is a secret: neither the day nor the reason reaches those who may not know it.
        foreach (var reader in new[] { admin, sales })
        {
            var sealedView = await (await reader.GetAsync(url)).ReadAsync<AuditDetail>();
            Assert.True(sealedView.Date is { Set: true, Sealed: true, FirstDay: null, WindowFrom: null });
            Assert.Null(sealedView.Edit);
            Assert.Null(sealedView.History.Single(h => h.Kind == "Rescheduled").Detail);
            var calendar = await (await reader.GetAsync($"{Audits}/calendar")).ReadAsync<CalendarResponse>();
            Assert.True(calendar.Audits.Single(a => a.AuditId == auditId).Date is { Sealed: true, FirstDay: null });
            Assert.Empty(calendar.Auditors.Single(a => a.AuditorId == record.Id).Busy);
        }

        // For a semi-announced audit the others know the range, so the auditor is busy for all of it.
        var semi = move with { Dates = new SetDatesRequest("SemiAnnounced", Today.AddDays(28), Today.AddDays(40), start, false) };
        Assert.Equal(2, (await (await operations.PostAsJsonAsync($"{url}/reschedule", semi)).ReadAsync<RescheduleResponse>()).Audit.TimesRescheduled);
        var months = await (await admin.GetAsync($"{Audits}/calendar")).ReadAsync<CalendarResponse>();
        Assert.Equal(new CalendarPeriod(Today.AddDays(28), Today.AddDays(40)), Assert.Single(months.Auditors.Single(a => a.AuditorId == record.Id).Busy));
        Assert.Equal(start, (await (await operations.GetAsync($"{Audits}/calendar")).ReadAsync<CalendarResponse>()).Audits.Single(a => a.AuditId == auditId).Date.FirstDay);

        // Moving it onto the auditor's leave takes the auditor off and sends the audit back to allocation.
        var away = Today.AddDays(50);
        (await operations.PostAsJsonAsync($"{Api}/auditors/{record.Id}/availability", new AvailabilityRequest("Leave", "Annual leave", away, away.AddDays(5)))).EnsureSuccessStatusCode();
        var lost = await (await operations.PostAsJsonAsync($"{url}/reschedule", move with { Dates = new SetDatesRequest("Announced", null, null, away, true) }))
            .ReadAsync<RescheduleResponse>();
        Assert.False(lost.AuditorKept);
        Assert.Equal(("ReadyToSchedule", (Guid?)null), (lost.Audit.Status, lost.Audit.AuditorId));
        Assert.Equal(["Rescheduled", "Reassigned"], lost.Audit.History.TakeLast(2).Select(h => h.Kind));
        Assert.Equal("Withdrawn", Assert.Single(lost.Audit.Offers!).Status);
        Assert.True(lost.Audit.Can is { Allocate: true, Reschedule: false, Reassign: false, Cancel: true });
        Assert.Equal("audits.not_booked", await (await operations.PostAsJsonAsync($"{url}/reschedule", move)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Single((await (await operations.GetAsync($"{Audits}/calendar")).ReadAsync<CalendarResponse>()).Auditors.Single(a => a.AuditorId == record.Id).Leave);
    }

    [Fact]
    public async Task A_booked_audit_is_reassigned_or_cancelled_until_the_auditor_arrives()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (auditId, auditor, record) = await VisitsTests.BookedAsync(
            factory, "UTR-AUDIT-2", new SetDatesRequest("Announced", null, null, Today.AddDays(15), true));
        var url = $"{Audits}/{auditId}";

        // Reassigning ends the auditor's access at once.
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync($"{url}/reassign", new ReasonRequest("Fell ill"))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsJsonAsync($"{url}/reassign", new ReasonRequest(" ")), "Reason");
        var free = await (await operations.PostAsJsonAsync($"{url}/reassign", new ReasonRequest("Fell ill"))).ReadAsync<AuditDetail>();
        Assert.Equal(("ReadyToSchedule", "Reassigned", "Fell ill"), (free.Status, free.History[^1].Kind, free.History[^1].Detail));
        Assert.Equal("Withdrawn", Assert.Single(free.Offers!).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await auditor.GetAsync($"{Api}/visits/{auditId}")).StatusCode);
        Assert.Equal("offers.not_assigned", await (await operations.PostAsJsonAsync($"{url}/reassign", new ReasonRequest("Fell ill"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // Cancelling withdraws the offer that is waiting, and is final.
        (await operations.PostAsJsonAsync($"{Api}/allocation/{auditId}/offers", new SendOfferRequest(record.Id, null, 48, ["In-app"], null))).EnsureSuccessStatusCode();
        var request = new CancelAuditRequest("Client", 5000, "The factory has closed");
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync($"{url}/cancel", request)).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsJsonAsync($"{url}/cancel", new CancelAuditRequest("Auditor", -1, null)), "RequestedBy", "Charge", "Reason");
        var off = await (await operations.PostAsJsonAsync($"{url}/cancel", request)).ReadAsync<AuditDetail>();
        Assert.Equal(("Cancelled", "Cancelled", "Client", 5000m), (off.Status, off.History[^1].Kind, off.History[^1].RequestedBy, off.History[^1].Charge!.Value));
        Assert.All(off.Offers!, o => Assert.Equal("Withdrawn", o.Status));
        Assert.True(off.Can is { Allocate: false, Reschedule: false, Reassign: false, Cancel: false });
        Assert.Equal("audits.cannot_cancel", await (await operations.PostAsJsonAsync($"{url}/cancel", request)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.DoesNotContain((await (await operations.GetAsync($"{Audits}/calendar")).ReadAsync<CalendarResponse>()).Audits, a => a.AuditId == auditId);
        Assert.Equal("Cancelled", (await (await admin.GetAsync(Audits)).ReadAsync<AuditListResponse>()).Items.Single(a => a.AuditId == auditId).Status);
        Assert.DoesNotContain((await (await operations.GetAsync($"{Api}/allocation")).ReadAsync<AllocationListResponse>()).Items, a => a.AuditId == auditId);
    }

    [Fact]
    public async Task The_reason_for_removing_an_auditor_is_sealed_with_a_secret_date()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var first = Today.AddDays(25);
        var (auditId, _, _) = await VisitsTests.BookedAsync(
            factory, "UTR-AUDIT-3", new SetDatesRequest("Unannounced", Today.AddDays(20), Today.AddDays(35), first, false));
        var url = $"{Audits}/{auditId}";
        const string Reason = "Travelling on the 25th day";

        var free = await (await operations.PostAsJsonAsync($"{url}/reassign", new ReasonRequest(Reason))).ReadAsync<AuditDetail>();
        Assert.Equal(("Reassigned", Reason), (free.History[^1].Kind, free.History[^1].Detail));

        foreach (var reader in new[] { admin, sales })
        {
            var response = await reader.GetAsync(url);
            Assert.DoesNotContain(Reason, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
            Assert.Null((await response.ReadAsync<AuditDetail>()).History.Single(h => h.Kind == "Reassigned").Detail);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var entries = await scope.ServiceProvider.GetRequiredService<SharedDbContext>().AuditEntries
            .Where(e => e.EntityId == auditId && e.Detail!.Contains("removed from the audit")).ToListAsync();
        Assert.Null(Assert.Single(entries).Reason);
    }
}
