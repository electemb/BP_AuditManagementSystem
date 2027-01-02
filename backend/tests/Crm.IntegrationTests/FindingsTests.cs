using System.Net;
using System.Net.Http.Json;
using Crm.Identity.Contracts;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using Microsoft.Extensions.DependencyInjection;
using static Crm.IntegrationTests.ApiClient;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class FindingsTests(CrmApiFactory factory)
{
    private const string Findings = $"{Api}/findings";
    private static readonly int[] AllChecks = [0, 1, 2, 3, 4];

    private static DateOnly Today => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);

    [Fact]
    public async Task Findings_are_followed_from_the_release_until_the_audit_is_closed()
    {
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var (other, _) = await factory.SignedInAsync(RoleNames.InternalAuditor);
        var (auditId, auditor, client) = await SubmittedAsync("UTR-FIND-1");
        var url = $"{Findings}/audits/{auditId}";
        var request = new FindingRequest("ZAA800100/1", "Fire exit partly blocked", "Major", Today.AddDays(60));

        // Findings start with the release.
        Assert.Equal("findings.not_open", await (await operations.PostAsJsonAsync(url, request)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("audits.not_released", await (await operations.PostAsync($"{url}/close", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync(url)).StatusCode);
        var link = await client();

        var empty = await (await auditor.GetAsync(url)).ReadAsync<AuditFindings>();
        Assert.True(empty is { NextReference: "ZAA800100/1", Can: { Add: true, Close: false }, Released: true });
        Assert.Equal(["Business critical", "Critical", "Major", "Minor"], empty.Severities.Select(s => s.Name));
        Assert.Equal(60, empty.Severities[2].Days);

        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsJsonAsync(url, new FindingRequest(null, null, null, null)), "Reference", "Title", "Severity", "DueOn");
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsJsonAsync(url, request with { Title = new string('x', 91) }), "Title");
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsJsonAsync(url, request with { Severity = "Huge" }), "Severity");
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsJsonAsync(url, request with { DueOn = Today.AddDays(-1) }), "DueOn");
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync(url, request)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync(url, request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.GetAsync(url)).StatusCode);

        // The first finding moves the audit on.
        var first = Assert.Single((await (await auditor.PostAsJsonAsync(url, request)).ReadAsync<AuditFindings>()).Items);
        Assert.True(first is { Status: "Open", Overdue: false, CanChange: true });
        Assert.Equal(Today, first.RaisedOn);
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsJsonAsync(url, request with { Reference = "zaa800100/1" }), "Reference");
        var both = await (await operations.PostAsJsonAsync(url, request with { Reference = "ZAA800100/2", Severity = "Minor", DueOn = Today })).ReadAsync<AuditFindings>();
        var second = both.Items.Single(f => f.Id != first.Id);
        Assert.Equal("ZAA800100/3", both.NextReference);
        var detail = await (await sales.GetAsync($"{Api}/audits/{auditId}")).ReadAsync<AuditDetail>();
        Assert.Equal("FindingsOpen", detail.Status);
        Assert.Single(detail.History, h => h.Kind == "FindingsOpen");

        // Everyone who sees the portal record sees them, and so does the client.
        var list = await (await sales.GetAsync(Findings)).ReadAsync<FindingListResponse>();
        Assert.Equal(2, list.Items.Count(f => f.AuditId == auditId && !f.CanChange));
        Assert.Empty(list.Audits);
        Assert.Contains((await (await operations.GetAsync(Findings)).ReadAsync<FindingListResponse>()).Audits, a => a.AuditId == auditId);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.GetAsync(Findings)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.GetAsync(Findings)).StatusCode);
        var shown = await (await factory.CreateClient().GetAsync($"{Api}/public/report-links/{link}")).ReadAsync<ClientReportResponse>();
        Assert.Equal(["Minor", "Major"], shown.Findings.Select(f => f.Severity));

        // The status follows the portal.
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsJsonAsync($"{Findings}/{first.Id}/status", new FindingStatusRequest("Overdue")), "Status");
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"{Findings}/{first.Id}/status", new FindingStatusRequest("Submitted"))).StatusCode);
        (await auditor.PostAsJsonAsync($"{Findings}/{first.Id}/status", new FindingStatusRequest("Submitted"))).EnsureSuccessStatusCode();
        Assert.Equal("findings.moved", await (await auditor.PostAsJsonAsync($"{Findings}/{first.Id}/status", new FindingStatusRequest("Submitted"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        await EnrollmentsTests.AssertFieldAsync(await auditor.PutAsJsonAsync($"{Findings}/{first.Id}", request with { Reference = second.Reference }), "Reference");
        var changed = await (await auditor.PutAsJsonAsync($"{Findings}/{first.Id}", request with { Title = "Fire exit blocked" })).ReadAsync<AuditFindings>();
        Assert.Equal(("Fire exit blocked", "Submitted"), (changed.Items.Single(f => f.Id == first.Id).Title, changed.Items.Single(f => f.Id == first.Id).Status));

        // Only Operations work on several at once and close the audit, when nothing is open.
        var ids = new FindingIdsRequest([first.Id, second.Id]);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsJsonAsync($"{Findings}/close", ids)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsync($"{url}/close", null)).StatusCode);
        Assert.Equal("findings.still_open", await (await operations.PostAsync($"{url}/close", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        (await operations.PostAsJsonAsync($"{Findings}/{second.Id}/status", new FindingStatusRequest("Closed"))).EnsureSuccessStatusCode();
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsJsonAsync($"{Findings}/close", new FindingIdsRequest([])), "Ids");
        Assert.Equal(1, (await (await operations.PostAsJsonAsync($"{Findings}/remind", ids)).ReadAsync<FindingsDoneResponse>()).Done);
        Assert.Equal(1, (await (await operations.PostAsJsonAsync($"{Findings}/close", ids)).ReadAsync<FindingsDoneResponse>()).Done);
        Assert.Equal(0, (await (await operations.PostAsJsonAsync($"{Findings}/close", ids)).ReadAsync<FindingsDoneResponse>()).Done);

        // Once closed, nothing changes any more.
        var closed = await (await operations.PostAsync($"{url}/close", null)).ReadAsync<AuditFindings>();
        Assert.True(closed.Can is { Add: false, Close: false } && closed.Items.All(f => !f.CanChange && f.ClosedOn == Today));
        Assert.Equal("findings.not_open", await (await auditor.PostAsJsonAsync($"{Findings}/{first.Id}/status", new FindingStatusRequest("Open"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("audits.not_released", await (await operations.PostAsync($"{url}/close", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var work = await (await auditor.GetAsync($"{Api}/my-work")).ReadAsync<MyWorkResponse>();
        Assert.Equal("Closed", Assert.Single(work.Closed).Status);
        Assert.Empty(work.ToComplete);
        Assert.Empty((await (await auditor.GetAsync($"{Api}/my-work/expenses")).ReadAsync<MyExpensesResponse>()).Audits);
        Assert.False((await (await operations.GetAsync($"{Api}/portal/{auditId}")).ReadAsync<AuditPortalDetail>()).Can.EditReference);
        Assert.Equal(("Closed", "All findings closed"), await LastStepAsync(sales, auditId));
    }

    [Fact]
    public async Task An_audit_cannot_be_closed_while_a_finding_is_being_added()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (auditId, _, release) = await SubmittedAsync("UTR-FIND-2");
        await release();

        await using var one = factory.Services.CreateAsyncScope();
        await using var two = factory.Services.CreateAsyncScope();
        var adding = one.ServiceProvider;
        var closing = two.ServiceProvider;
        (await adding.GetRequiredService<IPortalRepository>().FindAsync(auditId, default))!.Mark();
        (await closing.GetRequiredService<IPortalRepository>().FindAsync(auditId, default))!.Mark();
        Assert.True((await closing.GetRequiredService<IAuditRepository>().FindAsync(auditId, default))!.Close("No findings", DateTimeOffset.UtcNow));
        adding.GetRequiredService<IFindingRepository>().Add(new Finding(
            auditId, $"FD-T{Guid.NewGuid():N}"[..20], new FindingContent("ZAA800100/1", "Exit blocked", "Major", Today), Today, Guid.NewGuid(), DateTimeOffset.UtcNow));
        Assert.True(await adding.GetRequiredService<ISchedulingUnitOfWork>().TrySaveNewAsync(default));
        Assert.False(await closing.GetRequiredService<ISchedulingUnitOfWork>().TrySaveNewAsync(default));
        Assert.Equal("findings.still_open", await (await operations.PostAsync($"{Findings}/audits/{auditId}/close", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
    }

    private static async Task<(string Kind, string? Detail)> LastStepAsync(HttpClient reader, Guid auditId)
    {
        var step = (await (await reader.GetAsync($"{Api}/audits/{auditId}")).ReadAsync<AuditDetail>()).History[^1];
        return (step.Kind, step.Detail);
    }

    /// <summary>An audit that is submitted on the portal, and a function that releases its report and gives the client's secret.</summary>
    private async Task<(Guid AuditId, HttpClient Auditor, Func<Task<string>> Release)> SubmittedAsync(string payment)
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (reviewer, reviewerId) = await factory.SignedInAsync(RoleNames.Reviewer);
        var (auditId, auditor, _) = await VisitsTests.BookedAsync(factory, payment, new SetDatesRequest("Announced", null, null, Today, true));
        var portal = $"{Api}/portal/{auditId}";
        await ReviewsTests.FinishFieldworkAsync(operations, auditId);
        (await auditor.PutAsJsonAsync($"{portal}/reference", new PortalReferenceRequest("ZAA800100", "https://www.sedex.com/audits/ZAA800100"))).EnsureSuccessStatusCode();
        (await auditor.PostAsync($"{Api}/reviews/{auditId}/send", ReviewsTests.Submission(reviewerId))).EnsureSuccessStatusCode();
        (await reviewer.PostAsJsonAsync($"{Api}/reviews/{auditId}/approve", new ApproveReviewRequest(AllChecks, null))).EnsureSuccessStatusCode();
        (await auditor.PostAsJsonAsync($"{portal}/submission", new PortalSubmissionRequest(Today, null))).EnsureSuccessStatusCode();
        return (auditId, auditor, async () =>
            (await (await operations.PostAsync($"{portal}/release", PortalTests.Release("SecureLink", Today, "report.pdf"))).ReadAsync<AuditPortalDetail>()).LinkToken!);
    }
}
