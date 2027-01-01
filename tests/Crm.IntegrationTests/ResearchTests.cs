using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using Crm.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Crm.IntegrationTests.ApiClient;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ResearchTests(CrmApiFactory factory)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5.5));
    private static readonly string[] Categories =
    [
        "LitigationSearch", "PollutionBoardNotices", "MediaAndNgoReports", "PreviousAuditResults", "SanctionsAndBlacklist", "AuditorConflicts",
    ];

    private const string Research = $"{Api}/research";

    [Fact]
    public async Task Operations_researches_a_submitted_enrollment_and_a_go_approves_it()
    {
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, operationsId) = await factory.SignedInAsync(RoleNames.Operations);
        var enrollment = await SubmittedAsync(sales);

        Assert.Equal(HttpStatusCode.Forbidden, (await sales.PostAsync(StartUrl(enrollment), null)).StatusCode);
        var file = await (await operations.PostAsync(StartUrl(enrollment), null)).ReadAsync<ResearchResponse>();

        Assert.Equal("RS" + enrollment.Summary.Number[3..], file.Summary.Number);
        Assert.Equal("Open", file.Summary.Status);
        Assert.Equal("Pending", file.Summary.Risk);
        Assert.Equal(0, file.Summary.ChecksDone);
        Assert.Equal(6, file.Checks.Count);
        Assert.Equal("Litigation search", file.Checks[0].Label);
        Assert.True(file.CanEdit);
        Assert.False(file.CanApprove);
        Assert.Equal("research.cannot_start", await (await operations.PostAsync(StartUrl(enrollment), null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        var underResearch = await (await sales.GetAsync($"{Api}/enrollments/{enrollment.Summary.Id}")).ReadAsync<EnrollmentResponse>();
        Assert.Equal("UnderResearch", underResearch.Summary.Status);
        Assert.True(underResearch.Summary.IsLocked);
        Assert.Equal(new EnrollmentResearch(file.Summary.Id, "Open", false), underResearch.Research);

        // Too early, and a check with mistakes.
        var early = await operations.PostAsJsonAsync($"{Research}/{file.Summary.Id}/decision", new ResearchDecisionRequest("Go", null, null));
        Assert.Equal("research.checks_incomplete", await early.ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var bad = await operations.PutAsync(CheckUrl(file, "LitigationSearch"), Check(" ", Today.AddDays(1), "Severe", " "));
        await EnrollmentsTests.AssertFieldAsync(bad, "source", "checkedOn", "severity", "finding");
        var wrongFile = await operations.PutAsync(CheckUrl(file, "LitigationSearch"), Check("Court site", Today, "None", "Nothing found", "notes.exe"));
        await EnrollmentsTests.AssertFieldAsync(wrongFile, "file");

        var first = await (await operations.PutAsync(
                CheckUrl(file, "LitigationSearch"), Check("https://ecourts.example/search", Today, "Medium", "One pending labour dispute", "order.pdf")))
            .ReadAsync<ResearchResponse>();
        Assert.Equal(1, first.Summary.ChecksDone);
        Assert.Equal("Medium", first.Summary.Risk);
        Assert.Equal("order.pdf", first.Checks[0].FileName);
        Assert.NotNull(first.Checks[0].CheckedByName);
        var document = await operations.GetAsync(CheckUrl(file, "LitigationSearch") + "/file");
        Assert.Equal("application/pdf", document.Content.Headers.ContentType?.MediaType);
        Assert.Equal("%PDF-test", await document.Content.ReadAsStringAsync());

        foreach (var category in Categories.Skip(1))
        {
            (await operations.PutAsync(CheckUrl(file, category), Check("Register", Today, "None", "Nothing found"))).EnsureSuccessStatusCode();
        }

        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsJsonAsync($"{Research}/{file.Summary.Id}/decision", new ResearchDecisionRequest("GoWithConditions", " ", null)), "Conditions");
        var decided = await (await operations.PostAsJsonAsync(
                $"{Research}/{file.Summary.Id}/decision", new ResearchDecisionRequest("GoWithConditions", "Settle the dispute before the visit", null)))
            .ReadAsync<ResearchResponse>();

        Assert.Equal("GoWithConditions", decided.Summary.Status);
        Assert.Equal(Today, decided.Summary.DecidedOn);
        Assert.Equal("Settle the dispute before the visit", decided.Conditions);
        Assert.NotNull(decided.RecordedByName);
        Assert.Null(decided.ApprovedByName);
        Assert.False(decided.CanEdit);
        var late = await operations.PutAsync(CheckUrl(file, "LitigationSearch"), Check("Register", Today, "None", "Nothing found"));
        Assert.Equal("research.not_open", await late.ReadProblemCodeAsync(HttpStatusCode.Conflict));

        var approved = await (await sales.GetAsync($"{Api}/enrollments/{enrollment.Summary.Id}")).ReadAsync<EnrollmentResponse>();
        Assert.Equal("Approved", approved.Summary.Status);
        Assert.Equal("GoWithConditions", approved.Research!.Status);
        var company = await (await sales.GetAsync($"{Api}/companies/{enrollment.Summary.CompanyId}")).ReadAsync<CompanyResponse>();
        Assert.Equal("Medium", company.Risk);

        await using var scope = factory.Services.CreateAsyncScope();
        var entries = await scope.ServiceProvider.GetRequiredService<SharedDbContext>().AuditEntries
            .Where(e => e.EntityId == file.Summary.Id).ToListAsync();
        Assert.Contains(entries, e => e.Action == "Create" && e.ActorId == operationsId);
        Assert.Contains(entries, e => e.Action == "Approve" && e.Reason == "Settle the dispute before the visit");
        Assert.Contains(entries, e => e.Action == "File view");
    }

    [Fact]
    public async Task A_high_finding_needs_the_reviewer_who_can_return_it_or_close_the_enrollment()
    {
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (reviewer, _) = await factory.SignedInAsync(RoleNames.Reviewer);
        var enrollment = await SubmittedAsync(sales);
        var file = await (await operations.PostAsync(StartUrl(enrollment), null)).ReadAsync<ResearchResponse>();
        foreach (var category in Categories)
        {
            var severity = category == "PollutionBoardNotices" ? "High" : "None";
            (await operations.PutAsync(CheckUrl(file, category), Check("Register", Today, severity, "Recorded"))).EnsureSuccessStatusCode();
        }

        var decision = $"{Research}/{file.Summary.Id}/decision";
        var early = await reviewer.PostAsJsonAsync(decision, new ResearchDecisionRequest("Go", null, null));
        Assert.Equal("research.decision_not_allowed", await early.ReadProblemCodeAsync(HttpStatusCode.Forbidden));

        var proposed = await (await operations.PostAsJsonAsync(decision, new ResearchDecisionRequest("Go", null, null))).ReadAsync<ResearchResponse>();
        Assert.Equal("AwaitingApproval", proposed.Summary.Status);
        Assert.Equal("High", proposed.Summary.Risk);
        Assert.Equal("Go", proposed.Decision);
        Assert.Null(proposed.Summary.DecidedOn);
        Assert.False(proposed.CanEdit);
        var still = await (await sales.GetAsync($"{Api}/enrollments/{enrollment.Summary.Id}")).ReadAsync<EnrollmentResponse>();
        Assert.Equal("UnderResearch", still.Summary.Status);
        var own = await operations.PostAsJsonAsync(decision, new ResearchDecisionRequest("Go", null, null));
        Assert.Equal("research.needs_reviewer", await own.ReadProblemCodeAsync(HttpStatusCode.Forbidden));
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PostAsJsonAsync($"{Research}/{file.Summary.Id}/return", new ReasonRequest("Not mine to return"))).StatusCode);

        var seen = await (await reviewer.GetAsync($"{Research}/{file.Summary.Id}")).ReadAsync<ResearchResponse>();
        Assert.True(seen.CanApprove);
        var returned = await (await reviewer.PostAsJsonAsync($"{Research}/{file.Summary.Id}/return", new ReasonRequest("Attach the board's reply")))
            .ReadAsync<ResearchResponse>();
        Assert.Equal("Open", returned.Summary.Status);
        Assert.Equal("Attach the board's reply", returned.ReturnReason);
        Assert.Null(returned.Decision);

        (await operations.PostAsJsonAsync(decision, new ResearchDecisionRequest("Go", null, null))).EnsureSuccessStatusCode();
        await EnrollmentsTests.AssertFieldAsync(await reviewer.PostAsJsonAsync(decision, new ResearchDecisionRequest("NoGo", null, " ")), "Reason");
        var closed = await (await reviewer.PostAsJsonAsync(decision, new ResearchDecisionRequest("NoGo", null, "Active closure order from the pollution board")))
            .ReadAsync<ResearchResponse>();

        Assert.Equal("NoGo", closed.Summary.Status);
        Assert.NotNull(closed.ApprovedByName);
        Assert.NotEqual(closed.RecordedByName, closed.ApprovedByName);
        var rejected = await (await sales.GetAsync($"{Api}/enrollments/{enrollment.Summary.Id}")).ReadAsync<EnrollmentResponse>();
        Assert.Equal("Rejected", rejected.Summary.Status);
        var company = await (await sales.GetAsync($"{Api}/companies/{enrollment.Summary.CompanyId}")).ReadAsync<CompanyResponse>();
        Assert.Equal("High", company.Risk);
        var again = await reviewer.PostAsJsonAsync(decision, new ResearchDecisionRequest("Go", null, null));
        Assert.Equal("research.already_decided", await again.ReadProblemCodeAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Sales_sees_the_result_only_and_other_roles_see_nothing()
    {
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var (auditor, _) = await factory.SignedInAsync(RoleNames.InternalAuditor);
        var enrollment = await SubmittedAsync(sales);
        var file = await (await operations.PostAsync(StartUrl(enrollment), null)).ReadAsync<ResearchResponse>();
        (await operations.PutAsync(CheckUrl(file, "LitigationSearch"), Check("Register", Today, "High", "A serious case"))).EnsureSuccessStatusCode();

        var row = (await (await sales.GetAsync(Research)).ReadAsync<ResearchListItem[]>()).Single(r => r.Id == file.Summary.Id);
        Assert.Equal("Open", row.Status);
        Assert.Null(row.Risk);
        Assert.Null(row.ChecksDone);
        Assert.Equal(enrollment.Summary.Number, row.EnrollmentNumber);
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync($"{Research}/{file.Summary.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync(CheckUrl(file, "LitigationSearch") + "/file")).StatusCode);

        var full = (await (await operations.GetAsync(Research)).ReadAsync<ResearchListItem[]>()).Single(r => r.Id == file.Summary.Id);
        Assert.Equal("High", full.Risk);
        Assert.Equal(1, full.ChecksDone);

        Assert.Equal(HttpStatusCode.Forbidden, (await finance.GetAsync(Research)).StatusCode);
        // An auditor will see research for their own audits once audits exist.
        Assert.Empty(await (await auditor.GetAsync(Research)).ReadAsync<ResearchListItem[]>());
        Assert.Equal("research.findings_not_allowed", await (await auditor.GetAsync($"{Research}/{file.Summary.Id}")).ReadProblemCodeAsync(HttpStatusCode.Forbidden));
    }

    [Fact]
    public async Task Research_stops_while_the_enrollment_is_on_hold()
    {
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var enrollment = await SubmittedAsync(sales);
        var hold = $"{Api}/enrollments/{enrollment.Summary.Id}/hold";
        (await sales.PostAsJsonAsync(hold, new ReasonRequest("Client asked to wait"))).EnsureSuccessStatusCode();
        Assert.Equal("research.on_hold", await (await operations.PostAsync(StartUrl(enrollment), null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        (await sales.PostAsync($"{Api}/enrollments/{enrollment.Summary.Id}/resume", null)).EnsureSuccessStatusCode();
        var file = await (await operations.PostAsync(StartUrl(enrollment), null)).ReadAsync<ResearchResponse>();
        (await sales.PostAsJsonAsync(hold, new ReasonRequest("Client asked to wait again"))).EnsureSuccessStatusCode();

        var held = await (await operations.GetAsync($"{Research}/{file.Summary.Id}")).ReadAsync<ResearchResponse>();
        Assert.True(held.EnrollmentOnHold);
        Assert.False(held.CanEdit);
        var check = await operations.PutAsync(CheckUrl(file, "LitigationSearch"), Check("Register", Today, "None", "Nothing found"));
        Assert.Equal("research.on_hold", await check.ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("enrollments.in_use", await (await sales.DeleteAsync($"{Api}/enrollments/{enrollment.Summary.Id}")).ReadProblemCodeAsync(HttpStatusCode.Conflict));
    }

    private static string StartUrl(EnrollmentResponse enrollment) => $"{Api}/enrollments/{enrollment.Summary.Id}/research";

    private static string CheckUrl(ResearchResponse file, string category) => $"{Research}/{file.Summary.Id}/checks/{category}";

    private static async Task<EnrollmentResponse> SubmittedAsync(HttpClient sales) =>
        await (await sales.PostAsync($"{Api}/enrollments", EnrollmentsTests.Form(EnrollmentsTests.NewClientApplication()))).ReadAsync<EnrollmentResponse>();

    private static MultipartFormDataContent Check(string source, DateOnly checkedOn, string severity, string finding, string? fileName = null)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(source), "source" },
            { new StringContent(checkedOn.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)), "checkedOn" },
            { new StringContent(severity), "severity" },
            { new StringContent(finding), "finding" },
        };
        if (fileName is not null)
        {
            var file = new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-test"));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "file", fileName);
        }

        return form;
    }
}
