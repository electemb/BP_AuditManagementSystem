using System.Net;
using System.Net.Http.Json;
using Crm.Administration.Contracts;
using Crm.Administration.Infrastructure;
using Crm.Auditors.Infrastructure.Persistence;
using Crm.Clients.Infrastructure.Persistence;
using Crm.Identity.Contracts;
using Crm.Infrastructure.Common.Persistence;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Crm.IntegrationTests.ApiClient;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AdministrationTests(CrmApiFactory factory)
{
    private static DateOnly Today => QuotationsTests.Today;

    [Fact]
    public async Task Messages_to_clients_cannot_name_a_secret_date()
    {
        const string Templates = $"{Api}/message-templates";
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.GetAsync(Templates)).StatusCode);

        var list = await (await admin.GetAsync(Templates)).ReadAsync<MessageTemplateListResponse>();
        Assert.Equal(16, list.Items.Count);
        var released = list.Items.Single(t => t.EventName == "Report released");
        var url = $"{Templates}/{released.Id}";
        var request = new MessageTemplateRequest(["WhatsApp", "Email"], "Report for {{facility}}", "Open it: {{secure_link}}", true);
        await EnrollmentsTests.AssertFieldAsync(await admin.PutAsJsonAsync(url, new MessageTemplateRequest([], "", "", true)), "Channels", "Subject", "Body");
        await EnrollmentsTests.AssertFieldAsync(await admin.PutAsJsonAsync(url, request with { Body = "On {{ audit_date }}" }), "body");
        await EnrollmentsTests.AssertFieldAsync(await admin.PutAsJsonAsync(url, request with { Subject = "{{audit_date}}" }), "subject");
        await EnrollmentsTests.AssertFieldAsync(await admin.PutAsJsonAsync(url, request with { Body = "{{password}}" }), "body");
        Assert.Equal(["Email", "WhatsApp"], (await (await admin.PutAsJsonAsync(url, request)).ReadAsync<MessageTemplateResponse>()).Channels);
        Assert.False((await (await admin.PutAsJsonAsync($"{url}/enabled", new SwitchRequest(false))).ReadAsync<MessageTemplateResponse>()).Enabled);

        // The range of a semi-announced audit may be told, its day may not.
        var window = list.Items.Single(t => t.DateRule == "WindowOnly");
        await EnrollmentsTests.AssertFieldAsync(await admin.PutAsJsonAsync($"{Templates}/{window.Id}", request with { Body = "{{audit_date}}" }), "body");
        (await admin.PutAsJsonAsync($"{Templates}/{window.Id}", request with { Body = "{{window_start}} to {{window_end}}" })).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task The_audit_log_shows_when_an_entry_was_changed()
    {
        const string Log = $"{Api}/audit-log";
        var (admin, adminId) = await factory.SignedInAsync(RoleNames.Admin);
        var (reviewer, _) = await factory.SignedInAsync(RoleNames.Reviewer);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.GetAsync(Log)).StatusCode);

        // Written at the same moment, and still one after the other.
        await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
            (await admin.PostAsJsonAsync($"{Api}/rate-cards", QuotationsTests.Card())).EnsureSuccessStatusCode()));
        var log = await (await reviewer.GetAsync(Log)).ReadAsync<AuditLogResponse>();
        Assert.Contains(log.Items, i => i.Action == "Sign-in" && i.Role == RoleNames.Reviewer);
        Assert.Contains(log.Items, i => i is { Action: "Create", Number: > 0, Role: RoleNames.Admin });
        Assert.Equal(Today, log.To);
        await EnrollmentsTests.AssertFieldAsync(await admin.GetAsync($"{Log}?from=2027-02-01&to=2027-01-01"), "to");

        var sound = await (await admin.GetAsync($"{Log}/check")).ReadAsync<AuditLogCheckResponse>();
        Assert.True(sound is { BrokenAt: null, Entries: > 8 });

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SharedDbContext>();
        var entry = await db.AuditEntries.AsNoTracking().OrderByDescending(e => e.Number).FirstAsync(e => e.Detail != null);
        await db.AuditEntries.Where(e => e.Id == entry.Id).ExecuteUpdateAsync(e => e.SetProperty(x => x.Detail, "Nothing happened"));
        Assert.Equal(entry.Number, (await (await admin.GetAsync($"{Log}/check")).ReadAsync<AuditLogCheckResponse>()).BrokenAt);
        await db.AuditEntries.Where(e => e.Id == entry.Id).ExecuteUpdateAsync(e => e.SetProperty(x => x.Detail, entry.Detail));
        Assert.Null((await (await admin.GetAsync($"{Log}/check")).ReadAsync<AuditLogCheckResponse>()).BrokenAt);
    }

    [Fact]
    public async Task Old_records_are_removed_and_newer_ones_stay()
    {
        const string Retention = $"{Api}/retention";
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (sales, salesId) = await factory.SignedInAsync(RoleNames.Sales);
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.GetAsync(Retention)).StatusCode);
        var rules = await (await admin.GetAsync(Retention)).ReadAsync<RetentionListResponse>();
        Assert.False(rules.JobEnabled);
        Assert.Equal(7, rules.Items.Count);
        var gps = rules.Items.Single(r => r.Kind == "GpsCheckIns");
        await EnrollmentsTests.AssertFieldAsync(await admin.PutAsJsonAsync($"{Retention}/{gps.Id}", new RetentionPolicyRequest(0, "Days", null)), "KeepFor", "Unit", "Action");
        await EnrollmentsTests.AssertFieldAsync(await admin.PutAsJsonAsync($"{Retention}/{gps.Id}", new RetentionPolicyRequest(2, "Years", "Anonymise")), "action");
        Assert.Equal(30, (await (await admin.PutAsJsonAsync($"{Retention}/{gps.Id}", new RetentionPolicyRequest(30, "Months", "Delete"))).ReadAsync<RetentionPolicyResponse>()).KeepFor);

        // One closed audit from long ago, and one that only its check-in is old of.
        var old = await ClosedAsync(operations, "UTR-RET-1");
        var (kept, _, _) = await VisitsTests.BookedAsync(factory, "UTR-RET-2", new SetDatesRequest("Announced", null, null, Today, true));
        await ReviewsTests.FinishFieldworkAsync(operations, kept);
        var lead = await (await sales.PostAsJsonAsync($"{Api}/leads", ClientsTests.NewLead(salesId))).ReadAsync<Crm.Clients.Contracts.LeadResponse>();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var scheduling = scope.ServiceProvider.GetRequiredService<SchedulingDbContext>();
            await scheduling.Database.ExecuteSqlAsync($"UPDATE scheduling.audit_history SET at = at - interval '8 years' WHERE audit_id = {old}");
            await scheduling.Database.ExecuteSqlAsync(
                $"UPDATE scheduling.visits SET check_in_at = check_in_at - interval '3 years', check_out_at = check_out_at - interval '3 years', check_in_latitude = 11, check_in_longitude = 77 WHERE audit_id = {kept}");
            await scope.ServiceProvider.GetRequiredService<ClientsDbContext>().Database.ExecuteSqlAsync(
                $"UPDATE crm.leads SET updated_at = updated_at - interval '2 years' WHERE id = {lead.Id}");
            _ = scope.ServiceProvider.GetRequiredService<AuditorsDbContext>();
            await scope.ServiceProvider.GetRequiredService<RetentionRunner>().RunAsync(default);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await operations.GetAsync($"{Api}/audits/{old}")).StatusCode);

        // It is not opened again for the proforma that was paid.
        var left = await (await operations.GetAsync($"{Api}/allocation")).ReadAsync<AllocationListResponse>();
        Assert.DoesNotContain(left.Items, i => i.AuditId == old);
        Assert.Equal(HttpStatusCode.OK, (await operations.GetAsync($"{Api}/audits/{kept}")).StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var scheduling = scope.ServiceProvider.GetRequiredService<SchedulingDbContext>();
            Assert.Null((await scheduling.Visits.AsNoTracking().SingleAsync(v => v.AuditId == kept)).CheckInLatitude);
            var stripped = await scope.ServiceProvider.GetRequiredService<ClientsDbContext>().Leads.AsNoTracking().SingleAsync(l => l.Id == lead.Id);
            Assert.True(stripped is { ContactName: null, Email: null, Phone: "" } && stripped.BusinessName.Length > 0);

            // A second run on the same day does nothing.
            await scope.ServiceProvider.GetRequiredService<RetentionRunner>().RunAsync(default);
        }

        var ran = await (await admin.GetAsync(Retention)).ReadAsync<RetentionListResponse>();
        Assert.All(ran.Items, r => Assert.True(r.LastRunOn == Today && r.LastRemoved is not null));
        Assert.Equal(1, ran.Items.Single(r => r.Kind == "AuditRecords").LastRemoved);
        Assert.Null((await (await admin.GetAsync($"{Api}/audit-log/check")).ReadAsync<AuditLogCheckResponse>()).BrokenAt);
    }

    private async Task<Guid> ClosedAsync(HttpClient operations, string payment)
    {
        var (auditId, _, _) = await VisitsTests.BookedAsync(factory, payment, new SetDatesRequest("Announced", null, null, Today, true));
        (await operations.PostAsJsonAsync($"{Api}/audits/{auditId}/cancel", new CancelAuditRequest("Consultancy", null, "No longer needed"))).EnsureSuccessStatusCode();
        return auditId;
    }
}
