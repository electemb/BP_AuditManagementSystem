using System.Net;
using System.Net.Http.Json;
using Crm.Auditors.Contracts;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using Crm.Scheduling.Contracts;
using static Crm.IntegrationTests.ApiClient;
using ReasonRequest = Crm.Scheduling.Contracts.ReasonRequest;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AllocationTests(CrmApiFactory factory)
{
    private static readonly DateOnly Today = QuotationsTests.Today;
    private const string Allocation = $"{Api}/allocation";
    private const string Offers = $"{Api}/offers";
    private const string MyWork = $"{Api}/my-work";
    private static readonly string[] All = ["In-app", "Email", "WhatsApp"];
    private const string Auditors = $"{Api}/auditors";
    private const string Settings = $"{Api}/allocation-settings";

    [Fact]
    public async Task A_paid_audit_gets_dates_and_an_auditor_through_an_offer()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        (await admin.PostAsJsonAsync($"{Api}/rate-cards", QuotationsTests.Card())).EnsureSuccessStatusCode();
        var account = await (await admin.PostAsJsonAsync($"{Api}/bank-accounts", BillingTests.Rupees())).ReadAsync<BankAccountResponse>();

        // A signed agreement is not enough: the audit appears when the advance is in.
        var quotation = await QuotationsTests.SentAsync(sales, operations);
        var companyId = quotation.Summary.CompanyId;
        var agreement = await (await sales.PostAsync(
                $"{Api}/quotations/{quotation.Summary.Id}/agreement", QuotationsTests.Acceptance("ESignature", "Priya Raman", Today, 100)))
            .ReadAsync<AgreementResponse>();
        (await factory.CreateClient().PostAsJsonAsync(
            QuotationsTests.Link(agreement.ClientLinkToken!), new ClientSignatureRequest("Priya Raman", true))).EnsureSuccessStatusCode();
        var signed = (await (await sales.GetAsync($"{Api}/agreements/{agreement.Summary.Id}")).ReadAsync<AgreementResponse>()).Proforma!;
        var proforma = (await (await finance.GetAsync($"{Api}/proformas/{signed.Id}")).ReadAsync<ProformaResponse>()).Summary;
        Assert.Null(await FindAsync(operations, companyId));

        (await finance.PostAsync($"{Api}/payments", BillingTests.Payment(proforma.Id, proforma.Amount, "UTR-ALLOC-1", account.Id))).EnsureSuccessStatusCode();
        var waiting = await FindAsync(operations, companyId);
        Assert.NotNull(waiting);
        Assert.Matches(@"^AUD-\d{4}-\d{4}$", waiting.Number);
        Assert.Equal("ReadyToSchedule", waiting.Status);
        Assert.False(waiting.Date.Set);
        Assert.Empty(waiting.Candidates);
        Assert.True(waiting.Can is { SetDates: true, SetSecretDates: true, Allocate: true, UpdateOffers: true });
        var url = $"{Allocation}/{waiting.AuditId}";

        // Opening the list twice does not open the audit twice.
        var list = await (await operations.GetAsync(Allocation)).ReadAsync<AllocationListResponse>();
        Assert.Single(list.Items, i => i.AuditId == waiting.AuditId && i.Stage == "SetDates");

        // Two auditors: an employee, and an external auditor who has not declared any dates yet.
        var employeeRequest = AuditorsTests.Internal();
        var employee = await (await operations.PostAsync(Auditors, AuditorsTests.Form(employeeRequest))).ReadAsync<AuditorResponse>();
        var externalRequest = AuditorsTests.External() with { KycVerified = true, TermsSigned = true, NdaSigned = true };
        var external = await (await operations.PostAsync(Auditors, AuditorsTests.Form(externalRequest))).ReadAsync<AuditorResponse>();
        Assert.Equal("Active", external.Status);
        var employeeClient = await AuditorsTests.AcceptConductAsync(factory, employeeRequest);

        // No offer before the dates are set.
        Assert.Equal(
            "audits.no_dates",
            await (await operations.PostAsJsonAsync($"{url}/offers", new SendOfferRequest(employee.Id, null, 48, All, null))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // Dates: only Operations, not in the past, and a secret date needs a range that holds it.
        var first = Today.AddDays(20);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync($"{url}/dates", new SetDatesRequest("Announced", null, null, first, false))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PutAsJsonAsync($"{url}/dates", new SetDatesRequest("Later", null, null, null, false)), "Communication", "FirstDay");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PutAsJsonAsync($"{url}/dates", new SetDatesRequest("Unannounced", null, null, first, false)), "WindowFrom", "WindowTo");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PutAsJsonAsync($"{url}/dates", new SetDatesRequest("SemiAnnounced", first.AddDays(1), first.AddDays(9), first, false)), "FirstDay");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PutAsJsonAsync($"{url}/dates", new SetDatesRequest("Announced", null, null, Today.AddDays(-1), false)), "FirstDay");

        var dated = await (await operations.PutAsJsonAsync(
                $"{url}/dates", new SetDatesRequest("Unannounced", first.AddDays(-5), first.AddDays(10), first, true)))
            .ReadAsync<AllocationDetail>();
        Assert.Equal("Unannounced", dated.Communication);
        Assert.Equal(first, dated.Date.FirstDay);
        Assert.Equal(first.AddDays(dated.ManDays - 1), dated.Date.LastDay);
        Assert.False(dated.ClientConfirmed);
        Assert.NotNull(dated.Edit);

        // The employee passes every check. The external auditor has not said they are free.
        var mine = dated.Candidates.Single(c => c.AuditorId == employee.Id);
        Assert.True(mine.Eligible);
        Assert.Equal(0m, mine.Fee);
        Assert.Equal(6, mine.Rules.Count);
        Assert.Equal("Full time", mine.Employment);
        var theirs = dated.Candidates.Single(c => c.AuditorId == external.Id);
        Assert.False(theirs.Eligible);
        Assert.Equal("Freelancer", theirs.Employment);
        Assert.Contains(theirs.Rules, r => !r.Passed && r.Detail == "Has not declared these dates");

        // Nobody is offered work before they accept the code of conduct.
        Assert.Contains(theirs.Rules, r => !r.Passed && r.Detail == "Code of conduct not accepted");
        var externalClient = await AuditorsTests.AcceptConductAsync(factory, externalRequest);
        Assert.Equal(
            "offers.not_eligible",
            await (await operations.PostAsJsonAsync($"{url}/offers", new SendOfferRequest(external.Id, null, 48, All, null))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // An administrator sees that a date is set, but not the day, the range, or what the checks found.
        var forAdmin = await (await admin.GetAsync(url)).ReadAsync<AllocationDetail>();
        Assert.True(forAdmin.Date is { Set: true, Sealed: true, FirstDay: null, LastDay: null, WindowFrom: null, WindowTo: null });
        Assert.Null(forAdmin.Edit);
        Assert.All(forAdmin.Candidates.SelectMany(c => c.Rules), r => Assert.Contains(r.Detail, new[] { "Passed", "Not passed" }));
        Assert.False(forAdmin.Can.Allocate);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync($"{url}/offers", new SendOfferRequest(employee.Id, null, 48, All, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.GetAsync(Allocation)).StatusCode);

        // The offer: one at a time, and the dates are fixed while it waits.
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsJsonAsync($"{url}/offers", new SendOfferRequest(employee.Id, -1, 0, All, null)), "Fee", "ExpiresInHours");
        // Only the usual times, or the one the organisation has set, may be chosen.
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsJsonAsync($"{url}/offers", new SendOfferRequest(employee.Id, 5000, 36, All, null)), "ExpiresInHours");
        var offer = await (await operations.PostAsJsonAsync($"{url}/offers", new SendOfferRequest(employee.Id, 5000, 48, All, "Bring safety shoes")))
            .ReadAsync<OfferLine>();
        Assert.Matches(@"^OF-\d{4}$", offer.Number);
        Assert.Equal("Offered", offer.Status);
        Assert.Equal(0m, offer.Fee);
        Assert.Equal(All, offer.SentBy);
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsJsonAsync($"{url}/offers", new SendOfferRequest(employee.Id, null, 48, ["Fax"], null)), "Channels");
        Assert.Equal(
            "audits.offer_waiting",
            await (await operations.PostAsJsonAsync($"{url}/offers", new SendOfferRequest(employee.Id, null, 48, All, null))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal(
            "audits.offer_waiting",
            await (await operations.PutAsJsonAsync($"{url}/dates", new SetDatesRequest("Announced", null, null, first, false)))
                .ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // A reminder is for an offer that still waits, and for those who may change offers.
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync($"{Offers}/{offer.Id}/remind", null)).StatusCode);
        Assert.Equal("Offered", (await (await operations.PostAsync($"{Offers}/{offer.Id}/remind", null)).ReadAsync<OfferLine>()).Status);

        // The auditor sees the offer after signing in: only the date range of an unannounced audit, and no fee for an employee.
        var work = await (await employeeClient.GetAsync(MyWork)).ReadAsync<MyWorkResponse>();
        var myOffer = Assert.Single(work.Offers);
        Assert.Equal((offer.Id, "Offered", "Unannounced", "Bring safety shoes"), (myOffer.Id, myOffer.Status, myOffer.Communication, myOffer.Note));
        Assert.Null(myOffer.FirstDay);
        Assert.NotNull(myOffer.WindowFrom);
        Assert.Null(myOffer.Fee);
        Assert.NotNull(myOffer.DistanceKm);
        Assert.Empty(work.Booked);
        Assert.True(work is { External: false, ConductAccepted: true });

        // Nobody else can see or answer it: not Operations, not another auditor.
        Assert.Equal("my_work.not_an_auditor", await (await operations.GetAsync(MyWork)).ReadProblemCodeAsync(HttpStatusCode.Forbidden));
        Assert.Empty((await (await externalClient.GetAsync(MyWork)).ReadAsync<MyWorkResponse>()).Offers);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await externalClient.PostAsJsonAsync($"{MyWork}/offers/{offer.Id}/decline", new MyDeclineRequest("Too far", null))).StatusCode);

        // Declined by the auditor, with a reason from the list. Some reasons need details.
        await EnrollmentsTests.AssertFieldAsync(
            await employeeClient.PostAsJsonAsync($"{MyWork}/offers/{offer.Id}/decline", new MyDeclineRequest("Did not feel like it", null)), "Reason");
        await EnrollmentsTests.AssertFieldAsync(
            await employeeClient.PostAsJsonAsync($"{MyWork}/offers/{offer.Id}/decline", new MyDeclineRequest("Other", " ")), "Details");
        await EnrollmentsTests.AssertFieldAsync(
            await employeeClient.PostAsJsonAsync($"{MyWork}/offers/{offer.Id}/accept", new MyAcceptRequest(null, null, false)), "Conflict");
        await EnrollmentsTests.AssertFieldAsync(
            await employeeClient.PostAsJsonAsync($"{MyWork}/offers/{offer.Id}/accept", new MyAcceptRequest(false, null, false)), "Agreed");
        await EnrollmentsTests.AssertFieldAsync(
            await employeeClient.PostAsJsonAsync($"{MyWork}/offers/{offer.Id}/accept", new MyAcceptRequest(true, null, false)), "ConflictDetails");
        Assert.Equal(
            "Declined",
            (await (await employeeClient.PostAsJsonAsync($"{MyWork}/offers/{offer.Id}/decline", new MyDeclineRequest("Too far", null))).ReadAsync<MyReplyResponse>()).Status);
        Assert.Equal(
            "offers.closed",
            await (await employeeClient.PostAsJsonAsync($"{MyWork}/offers/{offer.Id}/decline", new MyDeclineRequest("Too far", null)))
                .ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var declined = (await (await operations.GetAsync(Offers)).ReadAsync<OfferListResponse>()).Items.Single(o => o.Id == offer.Id);
        Assert.Equal("Declined", declined.Status);
        Assert.Equal("Too far", declined.Reason);
        Assert.True(declined.AuditOpen);
        Assert.Equal(
            "offers.closed",
            await (await operations.PostAsync($"{Offers}/{offer.Id}/withdraw", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // The external auditor declares the days and becomes eligible. The fee comes from their rate.
        (await operations.PostAsJsonAsync($"{Auditors}/{external.Id}/availability", new AvailabilityRequest("Available", null, first.AddDays(-2), first.AddDays(10))))
            .EnsureSuccessStatusCode();
        var again = await (await operations.GetAsync(url)).ReadAsync<AllocationDetail>();
        var now = again.Candidates.Single(c => c.AuditorId == external.Id);
        Assert.True(now.Eligible);
        Assert.Equal(9000m * again.ManDays, now.Fee);
        Assert.Equal("Declined", again.Candidates.Single(c => c.AuditorId == employee.Id).EarlierReply);
        Assert.Null(again.OpenOffer);

        var second = await (await operations.PostAsJsonAsync($"{url}/offers", new SendOfferRequest(external.Id, null, 24, All, null))).ReadAsync<OfferLine>();
        Assert.Equal(now.Fee, second.Fee);

        // A conflict declared after the offer went out stops the acceptance (FR-SCH-11).
        (await operations.PostAsJsonAsync($"{Auditors}/{external.Id}/availability", new AvailabilityRequest("Leave", "Sick leave", first, first))).EnsureSuccessStatusCode();
        // The external auditor sees their fee. The offer goes back to Operations when the checks fail.
        Assert.Equal(now.Fee, (await (await externalClient.GetAsync(MyWork)).ReadAsync<MyWorkResponse>()).Offers.Single().Fee);
        Assert.Equal(
            "offers.no_longer_passes",
            await (await externalClient.PostAsJsonAsync($"{MyWork}/offers/{second.Id}/accept", new MyAcceptRequest(false, null, true)))
                .ReadProblemCodeAsync(HttpStatusCode.Conflict));
        var withdrawn = (await (await operations.GetAsync(Offers)).ReadAsync<OfferListResponse>()).Items.Single(o => o.Id == second.Id);
        Assert.Equal("Withdrawn", withdrawn.Status);
        Assert.NotNull(withdrawn.Reason);

        // Operations moves the audit to a day the employee is free, offers it again, and the employee accepts.
        var moved = await (await operations.PutAsJsonAsync($"{url}/dates", new SetDatesRequest("Announced", null, null, first.AddDays(3), true)))
            .ReadAsync<AllocationDetail>();
        Assert.True(moved.ClientConfirmed);
        Assert.Null(moved.Date.WindowFrom);
        Assert.Equal(first.AddDays(3), (await (await admin.GetAsync(url)).ReadAsync<AllocationDetail>()).Date.FirstDay);
        var third = await (await operations.PostAsJsonAsync($"{url}/offers", new SendOfferRequest(employee.Id, null, 48, ["In-app"], null))).ReadAsync<OfferLine>();
        var reply = await (await employeeClient.PostAsJsonAsync($"{MyWork}/offers/{third.Id}/accept", new MyAcceptRequest(false, null, true)))
            .ReadAsync<MyReplyResponse>();
        Assert.Equal(("Accepted", first.AddDays(3)), (reply.Status, reply.FirstDay!.Value));
        var assigned = (await (await operations.GetAsync(Offers)).ReadAsync<OfferListResponse>()).Items.Single(o => o.Id == third.Id);
        Assert.Equal("Accepted", assigned.Status);
        Assert.False(assigned.AuditOpen);
        var booked = Assert.Single((await (await employeeClient.GetAsync(MyWork)).ReadAsync<MyWorkResponse>()).Booked);
        Assert.Equal((waiting.AuditId, first.AddDays(3), "Scheduled"), (booked.AuditId, booked.FirstDay, booked.Status));
        Assert.NotNull(booked.Address);
        Assert.Equal(
            "offers.closed",
            await (await operations.PostAsync($"{Offers}/{third.Id}/remind", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        var scheduled = await (await operations.GetAsync(url)).ReadAsync<AllocationDetail>();
        Assert.Equal("Scheduled", scheduled.Status);
        Assert.Empty(scheduled.Candidates);
        Assert.Equal(3, scheduled.Offers.Count);
        Assert.DoesNotContain((await (await operations.GetAsync(Allocation)).ReadAsync<AllocationListResponse>()).Items, i => i.AuditId == waiting.AuditId);
        Assert.Equal(
            "audits.not_waiting",
            await (await operations.PostAsJsonAsync($"{url}/offers", new SendOfferRequest(external.Id, null, 48, All, null))).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // The offers list, and taking the audit back from the auditor.
        var offers = await (await admin.GetAsync(Offers)).ReadAsync<OfferListResponse>();
        Assert.False(offers.CanCreate);
        Assert.Equal(3, offers.Items.Count(o => o.AuditId == waiting.AuditId));
        Assert.Equal(
            "offers.not_assigned",
            await (await operations.PostAsJsonAsync($"{Offers}/{second.Id}/remove-auditor", new ReasonRequest("Wrong person"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsJsonAsync($"{Offers}/{assigned.Id}/remove-auditor", new ReasonRequest(" ")), "Reason");
        var removed = await (await operations.PostAsJsonAsync($"{Offers}/{assigned.Id}/remove-auditor", new ReasonRequest("Fell ill"))).ReadAsync<OfferLine>();
        Assert.Equal("Withdrawn", removed.Status);
        Assert.Equal("Fell ill", removed.Reason);
        Assert.True(removed.AuditOpen);
        var back = await (await operations.GetAsync(Offers)).ReadAsync<OfferListResponse>();
        Assert.Contains((await (await operations.GetAsync(Allocation)).ReadAsync<AllocationListResponse>()).Items, i => i.AuditId == waiting.AuditId);
        Assert.True(back.CanCreate && back.CanUpdate);
    }

    [Fact]
    public async Task An_administrator_sets_the_rotation_period_and_the_offer_reply_time()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);

        var before = await (await admin.GetAsync(Settings)).ReadAsync<AllocationSettingsResponse>();
        Assert.True(before.CanEdit);
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PutAsJsonAsync(Settings, new AllocationSettingsRequest(12, 24))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(await admin.PutAsJsonAsync(Settings, new AllocationSettingsRequest(-1, 0)), "RotationMonths", "OfferExpiryHours");

        var changed = await (await admin.PutAsJsonAsync(Settings, new AllocationSettingsRequest(36, 72))).ReadAsync<AllocationSettingsResponse>();
        Assert.Equal(36, changed.RotationMonths);
        Assert.Equal(72, changed.OfferExpiryHours);

        // The distance that flags a check-in is 500 metres until someone changes it, and stays when it is left out.
        Assert.Equal(500, changed.CheckInRadiusMetres);
        await EnrollmentsTests.AssertFieldAsync(await admin.PutAsJsonAsync(Settings, new AllocationSettingsRequest(36, 72, 10)), "CheckInRadiusMetres");
        Assert.Equal(800, (await (await admin.PutAsJsonAsync(Settings, new AllocationSettingsRequest(36, 72, 800))).ReadAsync<AllocationSettingsResponse>()).CheckInRadiusMetres);
        (await admin.PutAsJsonAsync(Settings, new AllocationSettingsRequest(before.RotationMonths, before.OfferExpiryHours, before.CheckInRadiusMetres))).EnsureSuccessStatusCode();
    }

    /// <summary>The audit of a company, as allocation shows it. Null when there is none yet.</summary>
    private static async Task<AllocationDetail?> FindAsync(HttpClient client, Guid companyId)
    {
        foreach (var item in (await (await client.GetAsync(Allocation)).ReadAsync<AllocationListResponse>()).Items)
        {
            var detail = await (await client.GetAsync($"{Allocation}/{item.AuditId}")).ReadAsync<AllocationDetail>();
            if (detail.CompanyId == companyId)
            {
                return detail;
            }
        }

        return null;
    }
}
