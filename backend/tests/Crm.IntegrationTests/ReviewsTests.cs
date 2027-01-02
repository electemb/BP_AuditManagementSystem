using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Crm.Auditors.Contracts;
using Crm.Identity.Contracts;
using Crm.Identity.Domain.Users;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using static Crm.IntegrationTests.ApiClient;
using ReasonRequest = Crm.Scheduling.Contracts.ReasonRequest;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ReviewsTests(CrmApiFactory factory)
{
    private const string Reviews = $"{Api}/reviews";
    private static readonly PortalReferenceRequest Reference = new("ZAA600218", "https://www.sedex.com/audits/ZAA600218");
    private static readonly int[] AllChecks = [0, 1, 2, 3, 4];

    private static DateOnly Today => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);

    [Fact]
    public async Task An_audit_is_sent_for_review_returned_and_approved()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var (reviewer, reviewerId) = await factory.SignedInAsync(RoleNames.Reviewer);
        var (other, _) = await factory.SignedInAsync(RoleNames.InternalAuditor);
        var (auditId, auditor, _) = await VisitsTests.BookedAsync(factory, "UTR-REVIEW-1", new SetDatesRequest("Announced", null, null, Today, true));
        var url = $"{Reviews}/{auditId}";

        // Nothing can be added before fieldwork is done.
        Assert.True((await (await auditor.GetAsync(url)).ReadAsync<AuditReviewDetail>()) is { Needed: true, Review: null, Can.Send: false });
        Assert.Equal("reviews.not_after_fieldwork", await (await auditor.PutAsJsonAsync(Portal(auditId), Reference)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        await FinishFieldworkAsync(operations, auditId);
        Assert.Equal("FieldworkDone", Assert.Single((await (await auditor.GetAsync($"{Api}/my-work")).ReadAsync<MyWorkResponse>()).ToComplete).Status);

        // The portal reference comes first. It is a web address, and never holds a password.
        Assert.Equal("reviews.no_reference", await (await auditor.PostAsync($"{url}/send", Submission(reviewerId))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        await EnrollmentsTests.AssertFieldAsync(await auditor.PutAsJsonAsync(Portal(auditId), new PortalReferenceRequest(" ", "sedex")), "Reference", "Link");
        await EnrollmentsTests.AssertFieldAsync(
            await auditor.PutAsJsonAsync(Portal(auditId), Reference with { Link = "https://me:secret@www.sedex.com/a" }), "Link");
        Assert.Equal(HttpStatusCode.Forbidden, (await reviewer.PutAsJsonAsync(Portal(auditId), Reference)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync(Portal(auditId), Reference)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync(Portal(auditId), Reference)).StatusCode);
        (await auditor.PutAsJsonAsync(Portal(auditId), Reference)).EnsureSuccessStatusCode();
        var ready = await (await auditor.GetAsync(url)).ReadAsync<AuditReviewDetail>();
        Assert.Equal((Reference.Reference, Reference.Link), (ready.Portal.Reference, ready.Portal.Link));
        Assert.True(ready.Can is { Send: true, Decide: false });
        Assert.Contains(ready.Reviewers, r => r.Id == reviewerId);

        // It goes to a Reviewer, with or without the draft report.
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsync($"{url}/send", Submission(null)), "ReviewerId");
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsync($"{url}/send", Submission(Guid.NewGuid())), "reviewerId");
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsync($"{url}/send", Submission(reviewerId, "draft.exe")), "file");
        Assert.Equal("reviews.not_in_review", await (await reviewer.PostAsJsonAsync($"{url}/return", new ReasonRequest("Too early"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var sent = await (await auditor.PostAsync($"{url}/send", Submission(reviewerId, "draft.pdf"))).ReadAsync<AuditReviewDetail>();
        Assert.True(sent is { Review: { Status: "InReview", TimesReturned: 0, DraftFileName: "draft.pdf", Note: "Please check the wage records" }, Can.Send: false });
        Assert.Equal("The phone was dead", sent.ManualReason);
        Assert.Equal("reviews.not_after_fieldwork", await (await auditor.PostAsync($"{url}/send", Submission(reviewerId))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // The office that works with reviews reads it, and so does the auditor. Nobody else does.
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.GetAsync(Reviews)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.GetAsync(Reviews)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{url}/draft")).StatusCode);
        Assert.Equal("application/pdf", (await reviewer.GetAsync($"{url}/draft")).Content.Headers.ContentType?.MediaType);
        var row = (await (await admin.GetAsync(Reviews)).ReadAsync<ReviewListResponse>()).Items.Single(r => r.AuditId == auditId);
        Assert.Equal(("InReview", "Manual", 0), (row.Status, row.Visit, row.TimesReturned));

        // Only a Reviewer decides. A return needs a reason and goes back to the auditor.
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PostAsJsonAsync($"{url}/approve", new ApproveReviewRequest(AllChecks, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsJsonAsync($"{url}/approve", new ApproveReviewRequest(AllChecks, null))).StatusCode);
        Assert.True((await (await reviewer.GetAsync(url)).ReadAsync<AuditReviewDetail>()).Can is { Decide: true, OwnAudit: false });
        await EnrollmentsTests.AssertFieldAsync(await reviewer.PostAsJsonAsync($"{url}/approve", new ApproveReviewRequest([0, 1, 1, 2, 3], null)), "checks");
        await EnrollmentsTests.AssertFieldAsync(await reviewer.PostAsJsonAsync($"{url}/return", new ReasonRequest(" ")), "Reason");
        var returned = await (await reviewer.PostAsJsonAsync($"{url}/return", new ReasonRequest("Attach the wage evidence"))).ReadAsync<AuditReviewDetail>();
        Assert.True(returned.Review is { Status: "Returned", TimesReturned: 1, Comments: "Attach the wage evidence", DecidedAt: not null });
        Assert.Equal("Returned", Assert.Single((await (await auditor.GetAsync($"{Api}/my-work")).ReadAsync<MyWorkResponse>()).ToComplete).Status);

        // Operations can send it again for the auditor. The old draft does not come along.
        (await operations.PutAsJsonAsync(Portal(auditId), Reference with { Reference = "ZAA600219" })).EnsureSuccessStatusCode();
        var again = await (await operations.PostAsync($"{url}/send", Submission(reviewerId))).ReadAsync<AuditReviewDetail>();
        Assert.True(again.Review is { Status: "InReview", TimesReturned: 1, DraftFileName: null, Comments: null, DecidedAt: null });
        Assert.Equal(HttpStatusCode.NotFound, (await reviewer.GetAsync($"{url}/draft")).StatusCode);

        var approved = await (await reviewer.PostAsJsonAsync($"{url}/approve", new ApproveReviewRequest(AllChecks, "Consistent with the evidence"))).ReadAsync<AuditReviewDetail>();
        Assert.True(approved is { Review: { Status: "Approved", TimesReturned: 1 }, Can: { Decide: false, Send: false } });
        Assert.Equal("reviews.not_in_review", await (await reviewer.PostAsJsonAsync($"{url}/return", new ReasonRequest("Changed my mind"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // The audit tells the whole story. Sales sees the steps, without what the Reviewer wrote.
        var audit = await (await operations.GetAsync($"{Api}/audits/{auditId}")).ReadAsync<AuditDetail>();
        Assert.Equal("UnderReview", audit.Status);
        Assert.Equal(["UnderReview", "Returned", "UnderReview", "ReviewApproved"], audit.History.TakeLast(4).Select(h => h.Kind));
        Assert.Equal("Attach the wage evidence", audit.History[^3].Detail);
        var forSales = await (await sales.GetAsync($"{Api}/audits/{auditId}")).ReadAsync<AuditDetail>();
        Assert.All(forSales.History.TakeLast(4), h => Assert.Null(h.Detail));
    }

    [Fact]
    public async Task A_reviewer_cannot_decide_on_an_audit_they_carried_out()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (_, someoneElse) = await factory.SignedInAsync(RoleNames.Reviewer);
        var (auditId, auditor, _) = await VisitsTests.BookedAsync(factory, "UTR-REVIEW-2", new SetDatesRequest("Announced", null, null, Today, true));
        var url = $"{Reviews}/{auditId}";
        await FinishFieldworkAsync(operations, auditId);

        // The auditor is given the Reviewer role as well. Only their own record shows their email in full.
        var email = (await (await auditor.GetAsync($"{Api}/auditors/me")).ReadAsync<AuditorResponse>()).Email!;
        Guid userId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var user = (await manager.FindByEmailAsync(email))!;
            userId = user.Id;
            Assert.True((await manager.AddToRoleAsync(user, RoleNames.Reviewer)).Succeeded);
        }

        var both = await factory.SignedInAsAsync(email);
        (await both.PutAsJsonAsync(Portal(auditId), Reference)).EnsureSuccessStatusCode();
        var ready = await (await both.GetAsync(url)).ReadAsync<AuditReviewDetail>();
        Assert.DoesNotContain(ready.Reviewers, r => r.Id == userId);
        Assert.Contains(ready.Reviewers, r => r.Id == someoneElse);
        await EnrollmentsTests.AssertFieldAsync(await both.PostAsync($"{url}/send", Submission(userId)), "reviewerId");
        (await both.PostAsync($"{url}/send", Submission(someoneElse))).EnsureSuccessStatusCode();

        Assert.True((await (await both.GetAsync(url)).ReadAsync<AuditReviewDetail>()).Can is { Decide: false, OwnAudit: true });
        Assert.Equal("reviews.own_audit", await (await both.PostAsJsonAsync($"{url}/approve", new ApproveReviewRequest(AllChecks, null))).ReadProblemCodeAsync(HttpStatusCode.Forbidden));
        Assert.Equal("reviews.own_audit", await (await both.PostAsJsonAsync($"{url}/return", new ReasonRequest("Not good"))).ReadProblemCodeAsync(HttpStatusCode.Forbidden));
    }

    [Fact]
    public async Task When_two_reviewers_decide_at_the_same_moment_only_the_first_counts()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (_, first) = await factory.SignedInAsync(RoleNames.Reviewer);
        var (_, second) = await factory.SignedInAsync(RoleNames.Reviewer);
        var (auditId, auditor, _) = await VisitsTests.BookedAsync(factory, "UTR-REVIEW-3", new SetDatesRequest("Announced", null, null, Today, true));
        var url = $"{Reviews}/{auditId}";
        await FinishFieldworkAsync(operations, auditId);
        (await auditor.PutAsJsonAsync(Portal(auditId), Reference)).EnsureSuccessStatusCode();
        (await auditor.PostAsync($"{url}/send", Submission(first))).EnsureSuccessStatusCode();

        // Both have the audit open, waiting for a decision.
        await using var one = factory.Services.CreateAsyncScope();
        await using var two = factory.Services.CreateAsyncScope();
        var approving = (await one.ServiceProvider.GetRequiredService<IReviewRepository>().FindAsync(auditId, default))!;
        var returning = (await two.ServiceProvider.GetRequiredService<IReviewRepository>().FindAsync(auditId, default))!;
        Assert.True(approving.Approve(null, first, DateTimeOffset.UtcNow));
        Assert.True(returning.Return("Attach the wage evidence", second, DateTimeOffset.UtcNow));

        Assert.True(await one.ServiceProvider.GetRequiredService<ISchedulingUnitOfWork>().TrySaveNewAsync(default));
        Assert.False(await two.ServiceProvider.GetRequiredService<ISchedulingUnitOfWork>().TrySaveNewAsync(default));
        Assert.True((await (await operations.GetAsync(url)).ReadAsync<AuditReviewDetail>()).Review is { Status: "Approved", TimesReturned: 0 });
    }

    private static string Portal(Guid auditId) => $"{Api}/portal/{auditId}/reference";

    internal static async Task FinishFieldworkAsync(HttpClient operations, Guid auditId)
    {
        (await operations.PostAsJsonAsync($"{Api}/visits/{auditId}/confirm", new ManualVisitRequest(Today, "00:00", "The phone was dead"))).EnsureSuccessStatusCode();
        (await operations.PostAsJsonAsync($"{Api}/visits/{auditId}/fieldwork-done", new ReasonRequest("Left at six"))).EnsureSuccessStatusCode();
    }

    internal static MultipartFormDataContent Submission(Guid? reviewerId, string? fileName = null)
    {
        var form = new MultipartFormDataContent { { new StringContent("Please check the wage records"), "note" } };
        if (reviewerId is { } id)
        {
            form.Add(new StringContent(id.ToString()), "reviewerId");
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
