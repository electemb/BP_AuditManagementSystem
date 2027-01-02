using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Crm.Identity.Contracts;
using Crm.Infrastructure.Common.Persistence;
using Crm.Portals.Infrastructure.Persistence;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Crm.IntegrationTests.ApiClient;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class PortalTests(CrmApiFactory factory)
{
    private const string Portal = $"{Api}/portal";
    private static readonly PortalReferenceRequest Reference = new("ZAA700100", "https://www.sedex.com/audits/ZAA700100");
    private static readonly int[] AllChecks = [0, 1, 2, 3, 4];

    private static DateOnly Today => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);

    [Fact]
    public async Task An_audit_is_followed_on_the_portal_submitted_and_released()
    {
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var (reviewer, reviewerId) = await factory.SignedInAsync(RoleNames.Reviewer);
        var (other, _) = await factory.SignedInAsync(RoleNames.InternalAuditor);
        var (auditId, auditor, _) = await VisitsTests.BookedAsync(factory, "UTR-PORTAL-1", new SetDatesRequest("Unannounced", Today, Today.AddDays(5), Today, true));
        var url = $"{Portal}/{auditId}";

        // Before fieldwork is done there is nothing to follow, for Operations neither.
        Assert.DoesNotContain((await (await operations.GetAsync(Portal)).ReadAsync<PortalListResponse>()).Items, i => i.AuditId == auditId);
        Assert.Equal("reviews.not_after_fieldwork", await (await operations.PutAsJsonAsync($"{url}/reference", Reference)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        await ReviewsTests.FinishFieldworkAsync(operations, auditId);
        Assert.Equal("reviews.no_reference", await (await auditor.PostAsJsonAsync($"{url}/stage", new PortalStageRequest(1, Today))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // The reference starts the first stage.
        var started = await (await auditor.PutAsJsonAsync($"{url}/reference", Reference)).ReadAsync<AuditPortalDetail>();
        Assert.Equal(["Reference created", "Audit in portal", "Draft report", "Published"], started.Stages.Select(s => s.Name));
        Assert.True(started is { Stage: 0, LateDays: null, SubmittedOn: null, StoresReport: true });
        Assert.Equal(Today, started.Stages[0].ReachedOn);
        Assert.True(started.Can is { EditReference: true, UpdateStage: true, Submit: false, Release: false, NewLink: false });

        // Stages go forward only, on a day that has been.
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsJsonAsync($"{url}/stage", new PortalStageRequest(null, null)), "Stage", "ReachedOn");
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsJsonAsync($"{url}/stage", new PortalStageRequest(1, Today.AddDays(1))), "ReachedOn");
        var moved = await (await auditor.PostAsJsonAsync($"{url}/stage", new PortalStageRequest(1, Today.AddDays(-1)))).ReadAsync<AuditPortalDetail>();
        Assert.Equal((1, Today.AddDays(-1)), (moved.Stage!.Value, moved.LastUpdateOn!.Value));
        Assert.Equal("portal.stage_reached", await (await auditor.PostAsJsonAsync($"{url}/stage", new PortalStageRequest(1, Today))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("portal.stage_reached", await (await auditor.PostAsJsonAsync($"{url}/stage", new PortalStageRequest(9, Today))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // Others read it at most. Sales must wait for the release, and another auditor's audit does not exist.
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.GetAsync(Portal)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.GetAsync(Portal)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"{url}/stage", new PortalStageRequest(2, Today))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reviewer.PostAsJsonAsync($"{url}/stage", new PortalStageRequest(2, Today))).StatusCode);
        Assert.Equal("portal.not_released", await (await sales.GetAsync(url)).ReadProblemCodeAsync(HttpStatusCode.Forbidden));
        Assert.DoesNotContain((await (await sales.GetAsync(Portal)).ReadAsync<PortalListResponse>()).Items, i => i.AuditId == auditId);
        Assert.Null((await (await sales.GetAsync($"{Api}/audits")).ReadAsync<AuditListResponse>()).Items.Single(a => a.AuditId == auditId).PortalReference);
        Assert.Equal(Reference.Reference, (await (await admin.GetAsync($"{Api}/audits")).ReadAsync<AuditListResponse>()).Items.Single(a => a.AuditId == auditId).PortalReference);
        Assert.True((await (await reviewer.GetAsync(url)).ReadAsync<AuditPortalDetail>()).Can is { EditReference: false, UpdateStage: false, Submit: false, Release: false });

        // The review comes first. While it runs only Operations correct the reference.
        var submission = new PortalSubmissionRequest(Today, "Uploaded with photos");
        Assert.Equal("portal.not_ready", await (await auditor.PostAsJsonAsync($"{url}/submission", submission)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        (await auditor.PostAsync($"{Api}/reviews/{auditId}/send", ReviewsTests.Submission(reviewerId))).EnsureSuccessStatusCode();
        Assert.Equal("portal.not_ready", await (await operations.PostAsJsonAsync($"{url}/submission", submission)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("reviews.not_after_fieldwork", await (await auditor.PutAsJsonAsync($"{url}/reference", Reference)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        (await operations.PutAsJsonAsync($"{url}/reference", Reference with { Reference = "ZAA700101" })).EnsureSuccessStatusCode();
        (await reviewer.PostAsJsonAsync($"{Api}/reviews/{auditId}/approve", new ApproveReviewRequest(AllChecks, null))).EnsureSuccessStatusCode();
        Assert.Equal("portal.not_submitted", await (await operations.PostAsync($"{url}/release", Release("PortalNotice", Today))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // The submission takes the audit to the stage before the last.
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsJsonAsync($"{url}/submission", submission with { SubmittedOn = null }), "SubmittedOn");
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsJsonAsync($"{url}/submission", submission with { SubmittedOn = Today.AddDays(1) }), "SubmittedOn");
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsJsonAsync($"{url}/submission", submission with { SubmittedOn = Today.AddDays(-1) }), "SubmittedOn");
        var submitted = await (await auditor.PostAsJsonAsync($"{url}/submission", submission)).ReadAsync<AuditPortalDetail>();
        Assert.True(submitted is { Stage: 2, Can: { Submit: false, Release: false, EditReference: false } });
        Assert.Equal((Today, Today), (submitted.SubmittedOn!.Value, submitted.Stages[2].ReachedOn!.Value));
        Assert.Equal("portal.not_ready", await (await operations.PostAsJsonAsync($"{url}/submission", submission)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var before = await (await sales.GetAsync($"{Api}/audits/{auditId}")).ReadAsync<AuditDetail>();
        Assert.Equal(("SubmittedOnPortal", "SubmittedOnPortal"), (before.Status, before.History[^1].Kind));
        Assert.Null(before.History[^1].Detail);
        Assert.Contains("ZAA700101", (await (await reviewer.GetAsync($"{Api}/audits/{auditId}")).ReadAsync<AuditDetail>()).History[^1].Detail, StringComparison.Ordinal);

        // Only Operations release it. A secure link needs the report.
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsync($"{url}/release", Release("PortalNotice", Today))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync($"{url}/release", Release("PortalNotice", Today))).StatusCode);
        Assert.Equal("portal.no_report", await (await operations.PostAsync($"{url}/link", null)).ReadProblemCodeAsync(HttpStatusCode.NotFound));
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync($"{url}/release", Release("Email", null)), "Method", "PublishedOn");
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync($"{url}/release", Release("SecureLink", Today.AddDays(1), "report.pdf")), "PublishedOn");
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync($"{url}/release", Release("SecureLink", Today.AddDays(-1), "report.pdf")), "PublishedOn");
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync($"{url}/release", Release("SecureLink", Today)), "file");
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync($"{url}/release", Release("SecureLink", Today, "report.exe")), "file");
        var released = await (await operations.PostAsync($"{url}/release", Release("SecureLink", Today, "report.pdf"))).ReadAsync<AuditPortalDetail>();
        Assert.True(released is { Stage: 3, ReportFileName: "report.pdf", ReleasedThrough: "SecureLink", LinkToken: not null, Can: { Release: false, UpdateStage: false, NewLink: true } });
        Assert.Equal("portal.not_submitted", await (await operations.PostAsync($"{url}/release", Release("PortalNotice", Today))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // The secret is given once. The client opens the report with it, without an account.
        Assert.Null((await (await operations.GetAsync(url)).ReadAsync<AuditPortalDetail>()).LinkToken);
        var client = factory.CreateClient();
        var link = $"{Api}/public/report-links/{released.LinkToken}";
        var seen = await (await client.GetAsync(link)).ReadAsync<ClientReportResponse>();
        Assert.Equal(("ZAA700101", Today, "report.pdf"), (seen.Reference, seen.PublishedOn, seen.FileName));
        Assert.Equal("application/pdf", (await client.GetAsync($"{link}/file")).Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Api}/public/report-links/guess/file")).StatusCode);

        // A new link ends the old one, and every link ends after its days.
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.PostAsync($"{url}/link", null)).StatusCode);
        var renewed = await (await operations.PostAsync($"{url}/link", null)).ReadAsync<AuditPortalDetail>();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(link)).StatusCode);
        link = $"{Api}/public/report-links/{renewed.LinkToken}";
        (await client.GetAsync(link)).EnsureSuccessStatusCode();
        await ChangeAsync(auditId, "report_link_expires_at = now() - interval '1 minute'");
        Assert.Equal("report_links.expired", await (await client.GetAsync($"{link}/file")).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // From the release on Sales sees the record and the report.
        Assert.Equal("ZAA700101", (await (await sales.GetAsync(url)).ReadAsync<AuditPortalDetail>()).Reference);
        Assert.Contains((await (await sales.GetAsync(Portal)).ReadAsync<PortalListResponse>()).Items, i => i is { Status: "ReportReleased", Stage: 3 } && i.AuditId == auditId);
        (await sales.GetAsync($"{url}/report")).EnsureSuccessStatusCode();
        (await auditor.GetAsync($"{url}/report")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{url}/report")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.GetAsync($"{url}/report")).StatusCode);
        var after = await (await sales.GetAsync($"{Api}/audits/{auditId}")).ReadAsync<AuditDetail>();
        Assert.Equal(("ReportReleased", "By secure link"), (after.Status, after.History[^1].Detail));
        Assert.NotNull(after.History[^2].Detail);
        Assert.Equal("ReportReleased", Assert.Single((await (await auditor.GetAsync($"{Api}/my-work")).ReadAsync<MyWorkResponse>()).ToComplete).Status);

        await using var scope = factory.Services.CreateAsyncScope();
        var entries = await scope.ServiceProvider.GetRequiredService<SharedDbContext>().AuditEntries.Where(e => e.EntityId == auditId).Select(e => e.Detail!).ToListAsync();
        Assert.Contains("The client opened the report report.pdf from their link.", entries);
        Assert.DoesNotContain(entries, e => e.Contains(released.LinkToken!, StringComparison.Ordinal) || e.Contains(renewed.LinkToken!, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_scheme_can_do_without_a_review_and_without_a_stored_report()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (auditId, auditor, _) = await VisitsTests.BookedAsync(factory, "UTR-PORTAL-2", new SetDatesRequest("Announced", null, null, Today, true));
        var url = $"{Portal}/{auditId}";
        await ReviewsTests.FinishFieldworkAsync(operations, auditId);
        (await auditor.PutAsJsonAsync($"{url}/reference", Reference)).EnsureSuccessStatusCode();

        await SetSchemeAsync(reviewRequired: false, storesReport: false);
        try
        {
            Assert.True((await (await auditor.GetAsync(url)).ReadAsync<AuditPortalDetail>()) is { StoresReport: false, Can.Submit: true });
            (await auditor.PostAsJsonAsync($"{url}/submission", new PortalSubmissionRequest(Today, null))).EnsureSuccessStatusCode();
            await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync($"{url}/release", Release("SecureLink", Today, "report.pdf")), "Method");
            var released = await (await operations.PostAsync($"{url}/release", Release("PortalNotice", Today, "report.pdf"))).ReadAsync<AuditPortalDetail>();
            Assert.True(released is { ReleasedThrough: "PortalNotice", ReportFileName: null, LinkToken: null, Can.NewLink: false });
            Assert.Equal(HttpStatusCode.NotFound, (await operations.GetAsync($"{url}/report")).StatusCode);
        }
        finally
        {
            await SetSchemeAsync(reviewRequired: true, storesReport: true);
        }
    }

    [Fact]
    public async Task An_audit_without_news_is_late_and_two_changes_at_once_do_not_mix()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (auditId, auditor, _) = await VisitsTests.BookedAsync(factory, "UTR-PORTAL-3", new SetDatesRequest("Announced", null, null, Today, true));
        var url = $"{Portal}/{auditId}";
        await ReviewsTests.FinishFieldworkAsync(operations, auditId);
        (await auditor.PutAsJsonAsync($"{url}/reference", Reference)).EnsureSuccessStatusCode();
        Assert.Equal("portal.not_late", await (await operations.PostAsync($"{url}/remind", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // Five days are allowed for this scheme, so the sixth is late.
        await ChangeAsync(auditId, $"last_update_on = '{Today.AddDays(-5).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}'");
        Assert.Null((await (await auditor.GetAsync(url)).ReadAsync<AuditPortalDetail>()).LateDays);
        await ChangeAsync(auditId, $"last_update_on = '{Today.AddDays(-6).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}'");
        Assert.Equal(6, (await (await auditor.GetAsync(url)).ReadAsync<AuditPortalDetail>()).LateDays);
        Assert.True((await (await operations.GetAsync(Portal)).ReadAsync<PortalListResponse>()).Items.Single(i => i.AuditId == auditId).Late);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsync($"{url}/remind", null)).StatusCode);
        (await operations.PostAsync($"{url}/remind", null)).EnsureSuccessStatusCode();

        await using var one = factory.Services.CreateAsyncScope();
        await using var two = factory.Services.CreateAsyncScope();
        string[] stages = ["Reference created", "Audit in portal", "Draft report", "Published"];
        var first = (await one.ServiceProvider.GetRequiredService<IPortalRepository>().FindAsync(auditId, default))!;
        var second = (await two.ServiceProvider.GetRequiredService<IPortalRepository>().FindAsync(auditId, default))!;
        Assert.True(first.MoveTo(2, stages, Today, Guid.NewGuid(), DateTimeOffset.UtcNow));
        second.ChangeReference("OTHER", Reference.Link!, Today, Guid.NewGuid(), DateTimeOffset.UtcNow);
        Assert.True(await one.ServiceProvider.GetRequiredService<ISchedulingUnitOfWork>().TrySaveNewAsync(default));
        Assert.False(await two.ServiceProvider.GetRequiredService<ISchedulingUnitOfWork>().TrySaveNewAsync(default));
        Assert.True((await (await auditor.GetAsync(url)).ReadAsync<AuditPortalDetail>()) is { Stage: 2, Reference: "ZAA700100", LateDays: null });
    }

    private async Task ChangeAsync(Guid auditId, string assignment)
    {
        await using var scope = factory.Services.CreateAsyncScope();
#pragma warning disable EF1002 // The assignment is written in this file.
        await scope.ServiceProvider.GetRequiredService<SchedulingDbContext>().Database.ExecuteSqlRawAsync(
            $"UPDATE scheduling.portal_records SET {assignment} WHERE audit_id = '{auditId}'");
#pragma warning restore EF1002
    }

    private async Task SetSchemeAsync(bool reviewRequired, bool storesReport)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PortalsDbContext>().Database.ExecuteSqlAsync(
            $"UPDATE portals.schemes SET review_required = {reviewRequired}, stores_report = {storesReport} WHERE code = 'SMETA'");
    }

    internal static MultipartFormDataContent Release(string method, DateOnly? publishedOn, string? fileName = null)
    {
        var form = new MultipartFormDataContent { { new StringContent(method), "method" } };
        if (publishedOn is { } day)
        {
            form.Add(new StringContent(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), "publishedOn");
        }

        if (fileName is not null)
        {
            var file = new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-test"));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "file", fileName);
        }

        return form;
    }
}
