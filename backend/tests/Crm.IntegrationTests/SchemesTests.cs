using System.Net;
using System.Net.Http.Json;
using Crm.Identity.Contracts;
using Crm.Portals.Contracts;
using Crm.Scheduling.Contracts;
using static Crm.IntegrationTests.ApiClient;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class SchemesTests(CrmApiFactory factory)
{
    private const string Schemes = $"{Api}/schemes";

    private static DateOnly Today => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);

    private static SchemeRequest Request(string name) => new(
        name, "Amfori", "https://www.amfori.org", "Site number", "Approved auditor", "Draft", true, false, 6,
        [new("Zero tolerance", 3), new("Minor", 90)], ["Registered", "Report sent", "Published"]);

    [Fact]
    public async Task An_admin_sets_up_a_scheme_and_others_read_it_at_most()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var name = $"Test scheme {Guid.NewGuid():N}"[..24];
        var request = Request(name);

        await EnrollmentsTests.AssertFieldAsync(
            await admin.PostAsJsonAsync(Schemes, new SchemeRequest(null, null, "sedex", null, null, "Old", false, false, 0, [], ["Only one"])),
            "Name", "PortalName", "PortalUrl", "FacilityIdLabel", "Qualification", "Status", "LateAfterDays", "Severities", "Stages");
        await EnrollmentsTests.AssertFieldAsync(
            await admin.PostAsJsonAsync(Schemes, request with { Severities = [new("Major", 10), new("major", 0)], Stages = ["A", "a", ""] }), "Severities", "Severities[1].Days", "Stages", "Stages[2]");
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PostAsJsonAsync(Schemes, request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync(Schemes)).StatusCode);

        var added = await (await admin.PostAsJsonAsync(Schemes, request)).ReadAsync<SchemeDetail>();
        Assert.True(added is { Code: "TESTSCHE", Status: "Draft", Audits: 0 } || added.Code.StartsWith("TESTSCHE", StringComparison.Ordinal));
        Assert.Equal(new SchemeSeveritySummary("Zero tolerance", 3), added.Severities[0]);
        await EnrollmentsTests.AssertFieldAsync(await admin.PostAsJsonAsync(Schemes, request with { Name = name.ToUpperInvariant() }), "Name");

        // Two schemes whose names start the same get different keys.
        var second = await (await admin.PostAsJsonAsync(Schemes, request with { Name = $"{name} B" })).ReadAsync<SchemeDetail>();
        Assert.NotEqual(added.Code, second.Code);

        var changed = await (await admin.PutAsJsonAsync($"{Schemes}/{added.Id}", request with { Name = $"{name} C", LateAfterDays = 9 })).ReadAsync<SchemeDetail>();
        Assert.Equal((added.Code, 9), (changed.Code, changed.LateAfterDays));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"{Schemes}/{Guid.NewGuid()}", request with { Name = "Nobody" })).StatusCode);

        var list = await (await operations.GetAsync(Schemes)).ReadAsync<SchemeListResponse>();
        Assert.False(list.CanManage);
        Assert.Contains(list.Items, s => s.Id == added.Id && s.Name == $"{name} C");
        Assert.True((await (await admin.GetAsync(Schemes)).ReadAsync<SchemeListResponse>()).CanManage);
    }

    [Fact]
    public async Task An_audit_on_the_portal_keeps_the_stages_it_started_with()
    {
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (auditId, auditor, _) = await VisitsTests.BookedAsync(factory, "UTR-SCHEME-1", new SetDatesRequest("Announced", null, null, Today, true));
        var portal = $"{Api}/portal/{auditId}";
        await ReviewsTests.FinishFieldworkAsync(operations, auditId);
        (await auditor.PutAsJsonAsync($"{portal}/reference", new PortalReferenceRequest("ZAA900100", "https://www.sedex.com/audits/ZAA900100"))).EnsureSuccessStatusCode();
        (await auditor.PostAsJsonAsync($"{portal}/stage", new PortalStageRequest(2, Today))).EnsureSuccessStatusCode();

        var smeta = (await (await admin.GetAsync(Schemes)).ReadAsync<SchemeListResponse>()).Items.Single(s => s.Code == "SMETA");
        Assert.True(smeta.Audits > 0);
        var asItWas = new SchemeRequest(
            smeta.Name, smeta.PortalName, smeta.PortalUrl, smeta.FacilityIdLabel, smeta.Qualification, smeta.Status, smeta.ReviewRequired, smeta.StoresReport, smeta.LateAfterDays,
            [.. smeta.Severities.Select(s => new SchemeSeverityRequest(s.Name, s.Days))], [.. smeta.Stages]);
        (await admin.PutAsJsonAsync($"{Schemes}/{smeta.Id}", asItWas with { Stages = ["Opened", "Done"] })).EnsureSuccessStatusCode();
        try
        {
            var seen = await (await auditor.GetAsync(portal)).ReadAsync<AuditPortalDetail>();
            Assert.Equal(smeta.Stages, seen.Stages.Select(s => s.Name));
            Assert.Equal(2, seen.Stage);
            Assert.Equal(4, (await (await operations.GetAsync($"{Api}/portal")).ReadAsync<PortalListResponse>()).Items.Single(i => i.AuditId == auditId).Stages.Count);
            (await auditor.PostAsJsonAsync($"{portal}/stage", new PortalStageRequest(3, Today))).EnsureSuccessStatusCode();
        }
        finally
        {
            (await admin.PutAsJsonAsync($"{Schemes}/{smeta.Id}", asItWas)).EnsureSuccessStatusCode();
        }
    }
}
