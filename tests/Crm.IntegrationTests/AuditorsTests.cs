using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Crm.Auditors.Contracts;
using Crm.Clients.Contracts;
using Crm.Identity.Contracts;
using static Crm.IntegrationTests.ApiClient;
using ReasonRequest = Crm.Auditors.Contracts.ReasonRequest;
using RevealRequest = Crm.Auditors.Contracts.RevealRequest;
using RevealResponse = Crm.Auditors.Contracts.RevealResponse;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuditorsTests(CrmApiFactory factory)
{
    private static readonly DateOnly Today = QuotationsTests.Today;
    private const string Auditors = $"{Api}/auditors";
    private const string Firms = $"{Api}/audit-firms";
    private const string Conduct = $"{Api}/code-of-conduct";

    [Fact]
    public async Task Operations_keeps_the_audit_firms()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var name = $"Southline Assurance {Guid.NewGuid():N}";

        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsync(Firms, Firm(name))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync(Firms, Firm(name))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync(Firms, Firm(" ", phone: "12", email: "nope", to: Today.AddDays(-1))), "Name", "Phone", "Email", "ContractTo");
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Firms, Firm(name, fileName: "contract.exe")), "file");

        var firm = await (await operations.PostAsync(Firms, Firm(name, fileName: "contract.pdf"))).ReadAsync<AuditFirmResponse>();
        Assert.Equal("Active", firm.Status);
        Assert.Equal("contract.pdf", firm.ContractFileName);
        Assert.Empty(firm.Auditors);
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Firms, Firm(name.ToUpperInvariant())), "name");

        // An administrator may change a firm but not add one.
        var ended = await (await admin.PutAsync($"{Firms}/{firm.Id}", Firm(name, status: "Ended"))).ReadAsync<AuditFirmResponse>();
        Assert.Equal("Ended", ended.Status);
        Assert.Equal("contract.pdf", ended.ContractFileName);

        var contract = await operations.GetAsync($"{Firms}/{firm.Id}/contract");
        Assert.Equal("application/pdf", contract.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await factory.SignedInAsync(RoleNames.Reviewer)).Client.GetAsync($"{Firms}/{firm.Id}/contract")).StatusCode);

        var list = await (await finance.GetAsync(Firms)).ReadAsync<AuditFirmListResponse>();
        Assert.Contains(list.Items, f => f.Id == firm.Id);
        Assert.False(list.CanCreate);

        // An ended firm takes no new auditors.
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Auditors, Form(Contract(firm.Id))), "FirmId");
    }

    [Fact]
    public async Task An_external_auditor_is_onboarded_step_by_step()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var (reviewer, _) = await factory.SignedInAsync(RoleNames.Reviewer);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var company = await (await sales.PostAsJsonAsync($"{Api}/companies", ClientsTests.NewCompany())).ReadAsync<CompanyResponse>();
        var firm = await (await operations.PostAsync(Firms, Firm($"Bengal Compliance {Guid.NewGuid():N}"))).ReadAsync<AuditFirmResponse>();

        var options = await (await operations.GetAsync($"{Auditors}/options")).ReadAsync<AuditorOptionsResponse>();
        Assert.Contains("Erode", options.Cities);
        Assert.Contains(options.Schemes, s => s.Code == "SMETA");
        Assert.Contains(options.Firms, f => f.Id == firm.Id);
        Assert.Contains(options.Companies, c => c.Id == company.Id);

        var good = Contract(firm.Id) with
        {
            Conflicts = [new ConflictLine(company.Id, "Worked here until 2024")],
        };
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync(Auditors, Form(good))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync(Auditors)).StatusCode);

        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync(Auditors, Form(good with { FullName = "", Languages = [], Rate = null })), "FullName", "Languages", "Rate");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync(Auditors, Form(good with { ContractFrom = null, Cv = [] })), "ContractFrom", "Education");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync(Auditors, Form(good with { Cv = [Education() with { Year = Today.Year + 1 }] })), "Cv[0].Year");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync(Auditors, Form(good with { Cv = [Education() with { FileKey = "degree" }] })), "Cv[0].File");
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Auditors, Form(good with { Pan = null })), "Pan");
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Auditors, Form(good with { AccountNumber = " " })), "AccountNumber");
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Auditors, Form(good with { BankName = null })), "BankName");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync(Auditors, Form(good with { Qualifications = [Line("NOPE")] })), "Qualifications[0].SchemeCode");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync(Auditors, Form(good with { Qualifications = [Line("SMETA") with { FileKey = "proof-0" }] })), "Qualifications[0].File");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync(Auditors, Form(good with { Conflicts = [new ConflictLine(Guid.NewGuid(), "Unknown")] })), "Conflicts[0].CompanyId");

        var withProof = good with
        {
            Qualifications = [Line("SMETA") with { FileKey = "proof-0" }, Line("HIGG", daysLeft: 20)],
            Cv = [Education() with { FileKey = "degree" }],
        };
        var created = await (await operations.PostAsync(
                Auditors, Form(withProof, ("proof-0", "certificate.pdf"), ("idFile", "passport.jpg"), ("degree", "degree.pdf"))))
            .ReadAsync<AuditorResponse>();
        Assert.Equal("Onboarding", created.Status);
        Assert.Equal(firm.Name, created.FirmName);
        Assert.Equal(("External", "Contract", Today, Today.AddDays(200)), (created.Type, created.Employment, created.ContractFrom!.Value, created.ContractTo!.Value));
        Assert.Null(created.ConductAcceptedAt);
        Assert.Equal(("Education", "degree.pdf"), (Assert.Single(created.Cv).Kind, created.Cv[0].FileName));
        Assert.Equal(new OnboardingResponse(false, false, false, true), created.Onboarding);
        Assert.Contains("XXXX", created.Phone);
        Assert.Contains("XXXX", created.Email);
        Assert.Equal(["Valid", "Expiring"], created.Qualifications.OrderByDescending(q => q.ValidTo).Select(q => q.Status));
        Assert.Equal("certificate.pdf", created.Qualifications.Single(q => q.SchemeCode == "SMETA").ProofFileName);
        Assert.Equal(company.TradeName, Assert.Single(created.Conflicts).CompanyName);
        Assert.Equal("XXXXXX821K", created.Terms!.Pan);
        Assert.Equal("passport.jpg", created.Terms.IdFileName);
        Assert.Equal("XXXXXXX3318", created.Bank!.AccountNumber);
        Assert.Equal(new AuditorRights(true, true, true, false, true, true), created.Can);
        var url = $"{Auditors}/{created.Id}";

        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Auditors, Form(good)), "Email");

        // Who sees what.
        var forAdmin = await (await admin.GetAsync(url)).ReadAsync<AuditorResponse>();
        Assert.NotNull(forAdmin.Terms);
        Assert.Null(forAdmin.Terms.Pan);
        Assert.True(forAdmin.Terms.PanOnFile);
        Assert.Null(forAdmin.Bank);
        Assert.False(forAdmin.MaySeeBank);
        var forFinance = await (await finance.GetAsync(url)).ReadAsync<AuditorResponse>();
        Assert.Equal(new AuditorRights(false, false, true, true, false, false), forFinance.Can);
        var forReviewer = await (await reviewer.GetAsync(url)).ReadAsync<AuditorResponse>();
        Assert.Null(forReviewer.Terms);
        Assert.Null(forReviewer.Bank);

        Assert.Equal(good.Phone, (await (await admin.PostAsJsonAsync($"{url}/reveal", new RevealRequest("phone", "Calling about an offer"))).ReadAsync<RevealResponse>()).Value);
        Assert.Equal(good.Email, (await (await operations.PostAsJsonAsync($"{url}/reveal", new RevealRequest("email", "Sending the terms"))).ReadAsync<RevealResponse>()).Value);
        Assert.Equal("AABCN4821K", (await (await operations.PostAsJsonAsync($"{url}/reveal", new RevealRequest("pan", "Checking the KYC"))).ReadAsync<RevealResponse>()).Value);
        Assert.Equal("50100223318", (await (await finance.PostAsJsonAsync($"{url}/reveal", new RevealRequest("account", "Paying the fee"))).ReadAsync<RevealResponse>()).Value);
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PostAsJsonAsync($"{url}/reveal", new RevealRequest("account", "Curious"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsJsonAsync($"{url}/reveal", new RevealRequest("phone", "Curious"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reviewer.PostAsJsonAsync($"{url}/reveal", new RevealRequest("pan", "Curious"))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsJsonAsync($"{url}/reveal", new RevealRequest("salary", "x")), "Field", "Reason");

        var proofId = created.Qualifications.Single(q => q.SchemeCode == "SMETA").Id;
        Assert.Equal("application/pdf", (await reviewer.GetAsync($"{url}/qualifications/{proofId}/file")).Content.Headers.ContentType?.MediaType);
        Assert.Equal("image/jpeg", (await operations.PostAsJsonAsync($"{url}/id-document/open", new ReasonRequest("Verifying identity"))).Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsJsonAsync($"{url}/id-document/open", new ReasonRequest("Curious"))).StatusCode);

        // Onboarding: three steps, then active.
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsync($"{url}/onboarding/Kyc", null)).StatusCode);
        Assert.Equal("Onboarding", (await (await operations.PostAsync($"{url}/onboarding/Kyc", null)).ReadAsync<AuditorResponse>()).Status);
        Assert.Equal("auditors.step_not_open", await (await operations.PostAsync($"{url}/onboarding/Kyc", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("auditors.step_not_open", await (await operations.PostAsync($"{url}/onboarding/Bank", null)).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        (await operations.PostAsync($"{url}/onboarding/Terms", null)).EnsureSuccessStatusCode();
        var active = await (await admin.PostAsync($"{url}/onboarding/Nda", null)).ReadAsync<AuditorResponse>();
        Assert.Equal("Active", active.Status);

        // An edit that sends the masked values and no numbers keeps what is stored.
        var edit = good with
        {
            Phone = created.Phone, Email = created.Email, Pan = null, AccountNumber = null, BankName = null, Ifsc = null, BaseCity = "Chennai",
            KycVerified = true, TermsSigned = true, NdaSigned = true,
            Qualifications = [new QualificationLine(proofId, "SMETA", "RSCA-99", Today.AddDays(-10), Today.AddDays(400), null)],
            Cv = [Education() with { Id = created.Cv[0].Id, Title = "M.Sc Environmental Science" }],
            Conflicts = [],
        };
        var edited = await (await admin.PutAsync(url, Form(edit))).ReadAsync<AuditorResponse>();
        Assert.Equal("Chennai", edited.BaseCity);
        Assert.Equal("Active", edited.Status);
        Assert.Empty(edited.Conflicts);
        var kept = Assert.Single(edited.Qualifications);
        Assert.Equal(("RSCA-99", "certificate.pdf"), (kept.RegistrationNumber, kept.ProofFileName));
        Assert.Equal(("M.Sc Environmental Science", "degree.pdf"), (Assert.Single(edited.Cv).Title, edited.Cv[0].FileName));
        Assert.Equal(good.Phone, (await (await admin.PostAsJsonAsync($"{url}/reveal", new RevealRequest("phone", "Checking the edit"))).ReadAsync<RevealResponse>()).Value);
        Assert.Equal("50100223318", (await (await finance.PostAsJsonAsync($"{url}/reveal", new RevealRequest("account", "Checking the edit"))).ReadAsync<RevealResponse>()).Value);
        await EnrollmentsTests.AssertFieldAsync(await admin.PutAsync(url, Form(edit with { Phone = "+91 98XXXXXX99" })), "Phone");

        var listed = (await (await reviewer.GetAsync(Auditors)).ReadAsync<AuditorListResponse>()).Items.Single(a => a.Id == created.Id);
        Assert.Equal(("External", "Contract", "Active", firm.Name), (listed.Type, listed.Employment, listed.Status, listed.FirmName));
        Assert.False(listed.ConductAccepted);
        var firms = await (await operations.GetAsync(Firms)).ReadAsync<AuditFirmListResponse>();
        Assert.Contains(firms.Items.Single(f => f.Id == firm.Id).Auditors, a => a.Id == created.Id);
    }

    [Fact]
    public async Task Qualifications_leave_and_the_end_of_an_engagement()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var created = await (await operations.PostAsync(Auditors, Form(Internal()))).ReadAsync<AuditorResponse>();
        Assert.Equal("Active", created.Status);
        Assert.Null(created.Onboarding);
        Assert.Null(created.Bank);
        var url = $"{Auditors}/{created.Id}";

        // Qualifications.
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsync($"{url}/qualifications", Qualification("HIGG", "FEM-1", "proof.pdf"))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync($"{url}/qualifications", Qualification("HIGG", "FEM-1", null)), "file");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync($"{url}/qualifications", Qualification("", "", "proof.pdf", to: Today.AddDays(-400))), "SchemeCode", "RegistrationNumber", "ValidTo");
        var added = await (await operations.PostAsync($"{url}/qualifications", Qualification("HIGG", "fem-v-20711", "proof.pdf"))).ReadAsync<AuditorResponse>();
        var higg = added.Qualifications.Single(q => q.SchemeCode == "HIGG");
        Assert.Equal(("FEM-V-20711", "proof.pdf", "Valid"), (higg.RegistrationNumber, higg.ProofFileName, higg.Status));

        var changed = await (await operations.PutAsync($"{url}/qualifications/{higg.Id}", Qualification("HIGG", "FEM-V-20711", null, to: Today.AddDays(-1))))
            .ReadAsync<AuditorResponse>();
        Assert.Equal(("Expired", "proof.pdf"), (changed.Qualifications.Single(q => q.Id == higg.Id).Status, changed.Qualifications.Single(q => q.Id == higg.Id).ProofFileName));
        var removed = await (await operations.DeleteAsync($"{url}/qualifications/{higg.Id}")).ReadAsync<AuditorResponse>();
        Assert.DoesNotContain(removed.Qualifications, q => q.Id == higg.Id);
        Assert.Equal(
            "auditors.qualification_not_found",
            await (await operations.DeleteAsync($"{url}/qualifications/{higg.Id}")).ReadProblemCodeAsync(HttpStatusCode.NotFound));

        // Leave. An employee declares no availability.
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsJsonAsync($"{url}/availability", new AvailabilityRequest("Leave", "Gardening", Today.AddDays(5), Today.AddDays(3))), "Label", "To");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsJsonAsync($"{url}/availability", new AvailabilityRequest("Available", null, Today, Today.AddDays(30))), "kind");
        var onLeave = await (await operations.PostAsJsonAsync(
                $"{url}/availability", new AvailabilityRequest("Leave", "Annual leave", Today.AddDays(3), Today.AddDays(5))))
            .ReadAsync<AuditorResponse>();
        var leave = Assert.Single(onLeave.Availability);
        Assert.Equal(("Leave", "Annual leave"), (leave.Kind, leave.Label));
        Assert.Empty((await (await operations.DeleteAsync($"{url}/availability/{leave.Id}")).ReadAsync<AuditorResponse>()).Availability);

        // Ending needs a reason, and closes the record.
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsJsonAsync($"{url}/end", new ReasonRequest("no")), "Reason");
        var ended = await (await operations.PostAsJsonAsync($"{url}/end", new ReasonRequest("Left the company"))).ReadAsync<AuditorResponse>();
        Assert.Equal(("Ended", Today, "Left the company"), (ended.Status, ended.EndedOn!.Value, ended.EndReason));
        Assert.False(ended.Can.Update);
        Assert.Equal("auditors.ended", await (await operations.PutAsync(url, Form(Internal()))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
        Assert.Equal("auditors.ended", await (await operations.PostAsJsonAsync($"{url}/end", new ReasonRequest("Again, please"))).ReadProblemCodeAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task A_cv_is_kept_entry_by_entry_with_the_audits_done_before_joining()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (finance, _) = await factory.SignedInAsync(RoleNames.Finance);
        var created = await (await operations.PostAsync(Auditors, Form(Internal()))).ReadAsync<AuditorResponse>();
        var url = $"{Auditors}/{created.Id}";
        var education = Assert.Single(created.Cv);
        Assert.True(created.Can.SeeHistory);

        var certificate = new CvLine(null, "Certification", "ISO 14001 lead auditor course", "Sample Certification Body", null, "LA-40211", null, Today.AddDays(-900), null, null, null, null);
        Assert.Equal(HttpStatusCode.Forbidden, (await finance.PostAsync($"{url}/cv", Form(certificate))).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync($"{url}/cv", Form(certificate with { Title = "", From = null })), "Title", "From");
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync($"{url}/cv", Form(certificate, ("file", "certificate.exe"))), "File");

        var added = await (await operations.PostAsync($"{url}/cv", Form(certificate, ("file", "certificate.pdf")))).ReadAsync<AuditorResponse>();
        var entry = added.Cv.Single(e => e.Kind == "Certification");
        Assert.Equal(("LA-40211", "certificate.pdf"), (entry.Reference, entry.FileName));
        Assert.Equal("application/pdf", (await finance.GetAsync($"{url}/cv/{entry.Id}/file")).Content.Headers.ContentType?.MediaType);

        // The kind of an entry stays what it was, and the certificate is kept when none is sent.
        var changed = await (await operations.PutAsync(
                $"{url}/cv/{entry.Id}", Form(certificate with { Kind = "Experience", Title = "ISO 45001 lead auditor course", To = Today.AddDays(200) })))
            .ReadAsync<AuditorResponse>();
        var after = changed.Cv.Single(e => e.Id == entry.Id);
        Assert.Equal(("Certification", "ISO 45001 lead auditor course", "certificate.pdf"), (after.Kind, after.Title, after.FileName));

        Assert.Equal(education.Id, Assert.Single((await (await operations.DeleteAsync($"{url}/cv/{entry.Id}")).ReadAsync<AuditorResponse>()).Cv).Id);
        Assert.Equal("auditors.cv_not_found", await (await operations.DeleteAsync($"{url}/cv/{entry.Id}")).ReadProblemCodeAsync(HttpStatusCode.NotFound));
        Assert.Equal("auditors.last_education", await (await operations.DeleteAsync($"{url}/cv/{education.Id}")).ReadProblemCodeAsync(HttpStatusCode.Conflict));

        // Audits done before joining count in the history.
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync($"{url}/past-audits", PastAudit("", "NOPE", Today.AddDays(1), "0", "Chief")), "Client", "ManDays", "Role");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync($"{url}/past-audits", PastAudit("Sample Apparel, Erode", "NOPE", Today.AddDays(-400), "2", "Team auditor")), "SchemeCode");
        await EnrollmentsTests.AssertFieldAsync(
            await operations.PostAsync($"{url}/past-audits", PastAudit("Sample Apparel, Erode", "SMETA", Today.AddDays(1), "2", "Team auditor")), "AuditedOn");
        var withPast = await (await operations.PostAsync(
                $"{url}/past-audits", PastAudit("Sample Apparel, Erode", "SMETA", Today.AddDays(-400), "2", "Team auditor", "report.pdf")))
            .ReadAsync<AuditorResponse>();
        var past = Assert.Single(withPast.PastAudits);
        Assert.Equal(("Sample Apparel, Erode", "Sedex SMETA", 2, "Team auditor", "report.pdf"), (past.Client, past.SchemeName, past.ManDays, past.Role, past.ProofFileName));
        Assert.Equal("application/pdf", (await operations.GetAsync($"{url}/past-audits/{past.Id}/file")).Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task An_auditor_gets_a_login_and_accepts_the_code_of_conduct()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (admin, _) = await factory.SignedInAsync(RoleNames.Admin);
        var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
        var request = External();
        var created = await (await operations.PostAsync(Auditors, Form(request))).ReadAsync<AuditorResponse>();
        Assert.Equal("Freelancer", created.Employment);

        // The email of any user is taken, not only that of another auditor.
        var colleague = await factory.CreateUserAsync(RoleNames.Sales);
        await EnrollmentsTests.AssertFieldAsync(await operations.PostAsync(Auditors, Form(Internal() with { Email = colleague.Email })), "Email");

        // The office sees who has accepted. Sales has no part in the pool.
        Assert.Equal(HttpStatusCode.Forbidden, (await sales.GetAsync(Conduct)).StatusCode);
        var forOffice = await (await operations.GetAsync(Conduct)).ReadAsync<ConductResponse>();
        Assert.NotEmpty(forOffice.Sections);
        Assert.Null(forOffice.Mine);
        Assert.Equal((false, true), (forOffice.CanPublish, forOffice.CanRemind));
        Assert.Null(forOffice.Acceptances.Single(a => a.AuditorId == created.Id).AcceptedAt);
        Assert.True((await (await operations.PostAsync($"{Conduct}/remind", null)).ReadAsync<ReminderResponse>()).Auditors >= 1);

        // The login was made with the auditor, waiting for its invitation.
        await factory.ActivateAsync(request.Email!);
        var auditor = await factory.SignedInAsAsync(request.Email!);
        var mine = await (await auditor.GetAsync(Conduct)).ReadAsync<ConductResponse>();
        Assert.Empty(mine.Acceptances);
        Assert.Equal((created.Id, "Freelancer"), (mine.Mine!.AuditorId, mine.Mine.Employment));
        Assert.Null(mine.Mine.AcceptedAt);
        Assert.Equal((false, false), (mine.CanPublish, mine.CanRemind));
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsync($"{Conduct}/remind", null)).StatusCode);

        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsJsonAsync($"{Conduct}/accept", new AcceptConductRequest(" ", false)), "FullName", "Agreed");
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsJsonAsync($"{Conduct}/accept", new AcceptConductRequest("Someone Else", true)), "FullName");
        var accepted = await (await auditor.PostAsJsonAsync($"{Conduct}/accept", new AcceptConductRequest(request.FullName!.ToUpperInvariant(), true)))
            .ReadAsync<ConductResponse>();
        Assert.NotNull(accepted.Mine!.AcceptedAt);
        Assert.NotNull((await (await operations.GetAsync($"{Auditors}/{created.Id}")).ReadAsync<AuditorResponse>()).ConductAcceptedAt);
        Assert.Equal("conduct.not_an_auditor", await (await operations.PostAsJsonAsync($"{Conduct}/accept", new AcceptConductRequest("Me", true))).ReadProblemCodeAsync(HttpStatusCode.Forbidden));

        // A new version asks everyone again. Only an administrator publishes one.
        var next = new PublishConductRequest($"T-{Guid.NewGuid():N}"[..12], [new ConductSectionLine("Independence", "Declare any tie to a client.")]);
        Assert.Equal(HttpStatusCode.Forbidden, (await operations.PostAsJsonAsync(Conduct, next)).StatusCode);
        await EnrollmentsTests.AssertFieldAsync(
            await admin.PostAsJsonAsync(Conduct, new PublishConductRequest("", [new ConductSectionLine("", "")])), "Version", "Sections[0].Heading", "Sections[0].Text");
        await EnrollmentsTests.AssertFieldAsync(await admin.PostAsJsonAsync(Conduct, next with { Version = forOffice.Version }), "Version");
        var published = await (await admin.PostAsJsonAsync(Conduct, next)).ReadAsync<ConductResponse>();
        Assert.Equal((next.Version, Today, true), (published.Version, published.InForceFrom, published.CanPublish));
        Assert.All(published.Acceptances, a => Assert.Null(a.AcceptedAt));
        Assert.Null((await (await auditor.GetAsync(Conduct)).ReadAsync<ConductResponse>()).Mine!.AcceptedAt);

        // Ending the engagement ends the login.
        (await operations.PostAsJsonAsync($"{Auditors}/{created.Id}/end", new ReasonRequest("Contract not renewed"))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await auditor.GetAsync(Conduct)).StatusCode);
    }

    [Fact]
    public async Task A_user_with_an_auditor_role_but_no_record_sees_nothing()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var (auditor, _) = await factory.SignedInAsync(RoleNames.InternalAuditor);
        var created = await (await operations.PostAsync(Auditors, Form(Internal()))).ReadAsync<AuditorResponse>();

        // Auditors hold the pool permissions for their own record only, and no record is linked to an account yet.
        Assert.Empty((await (await auditor.GetAsync(Auditors)).ReadAsync<AuditorListResponse>()).Items);
        Assert.Equal(HttpStatusCode.NotFound, (await auditor.GetAsync($"{Auditors}/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PutAsync($"{Auditors}/{created.Id}", Form(Internal()))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsJsonAsync($"{Auditors}/{created.Id}/end", new ReasonRequest("Not mine to end"))).StatusCode);
        Assert.Empty((await (await auditor.GetAsync(Firms)).ReadAsync<AuditFirmListResponse>()).Items);
        Assert.Equal("auditors.no_record", await (await auditor.GetAsync($"{Auditors}/me")).ReadProblemCodeAsync(HttpStatusCode.Forbidden));
    }

    [Fact]
    public async Task An_auditor_keeps_their_own_profile_and_dates()
    {
        var (operations, _) = await factory.SignedInAsync(RoleNames.Operations);
        var request = External();
        var created = await (await operations.PostAsync(Auditors, Form(request))).ReadAsync<AuditorResponse>();
        var other = await (await operations.PostAsync(Auditors, Form(Internal()))).ReadAsync<AuditorResponse>();
        var auditor = await AcceptConductAsync(factory, request);
        var url = $"{Auditors}/{created.Id}";

        // Their own record, with contact details in full and the bank account masked. No rights over the pool.
        var mine = await (await auditor.GetAsync($"{Auditors}/me")).ReadAsync<AuditorResponse>();
        Assert.Equal((created.Id, request.Phone, request.Email), (mine.Id, mine.Phone, mine.Email));
        Assert.Equal(9000m, mine.Terms!.Rate);
        Assert.StartsWith("XXXX", mine.Bank!.AccountNumber, StringComparison.Ordinal);
        Assert.True(mine.Can is { Update: false, RevealContact: false, RevealPan: false, RevealAccount: false, OpenIdDocument: false });
        Assert.Equal(created.Id, (await (await auditor.GetAsync(url)).ReadAsync<AuditorResponse>()).Id);
        Assert.Empty((await (await auditor.GetAsync(Auditors)).ReadAsync<AuditorListResponse>()).Items);

        // Someone else's record stays closed, and so do the office's own changes to theirs.
        Assert.Equal(HttpStatusCode.NotFound, (await auditor.GetAsync($"{Auditors}/{other.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsync($"{Auditors}/{other.Id}/cv", Form(Education()))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PutAsync(url, Form(request with { Rate = 99000 }))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsync($"{url}/onboarding/Kyc", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PostAsJsonAsync($"{url}/end", new ReasonRequest("Leaving"))).StatusCode);

        // Contact details.
        await EnrollmentsTests.AssertFieldAsync(
            await auditor.PutAsJsonAsync($"{Auditors}/me/contact", new MyContactRequest("12", "Atlantis", [])), "Phone", "BaseCity", "Languages");
        var moved = await (await auditor.PutAsJsonAsync($"{Auditors}/me/contact", new MyContactRequest("+91 98840 99001", "Chennai", ["English", "Hindi"])))
            .ReadAsync<AuditorResponse>();
        Assert.Equal(("+91 98840 99001", "Chennai"), (moved.Phone, moved.BaseCity));
        Assert.Equal(["English", "Hindi"], moved.Languages);

        // A conflict of interest, once for a company.
        var companies = (await (await auditor.GetAsync($"{Auditors}/options")).ReadAsync<AuditorOptionsResponse>()).Companies;
        var companyId = companies.FirstOrDefault()?.Id ?? await NewCompanyAsync();
        await EnrollmentsTests.AssertFieldAsync(await auditor.PostAsJsonAsync($"{Auditors}/me/conflicts", new MyConflictRequest(null, " ")), "CompanyId", "Reason");
        await EnrollmentsTests.AssertFieldAsync(
            await auditor.PostAsJsonAsync($"{Auditors}/me/conflicts", new MyConflictRequest(Guid.NewGuid(), "Unknown company")), "companyId");
        var declared = await (await auditor.PostAsJsonAsync($"{Auditors}/me/conflicts", new MyConflictRequest(companyId, "My brother is the HR manager")))
            .ReadAsync<AuditorResponse>();
        Assert.Single(declared.Conflicts, c => c.CompanyId == companyId);
        await EnrollmentsTests.AssertFieldAsync(
            await auditor.PostAsJsonAsync($"{Auditors}/me/conflicts", new MyConflictRequest(companyId, "Again")), "companyId");

        // Their own dates: from today onwards, and not over dates already given.
        await EnrollmentsTests.AssertFieldAsync(
            await auditor.PostAsJsonAsync($"{url}/availability", new AvailabilityRequest("Available", null, Today.AddDays(-1), Today.AddDays(5))), "from");
        var dated = await (await auditor.PostAsJsonAsync($"{url}/availability", new AvailabilityRequest("Available", null, Today.AddDays(3), Today.AddDays(9))))
            .ReadAsync<AuditorResponse>();
        await EnrollmentsTests.AssertFieldAsync(
            await auditor.PostAsJsonAsync($"{url}/availability", new AvailabilityRequest("Available", null, Today.AddDays(9), Today.AddDays(12))), "from");
        (await auditor.PostAsJsonAsync($"{url}/availability", new AvailabilityRequest("Leave", "Sick leave", Today.AddDays(9), Today.AddDays(9)))).EnsureSuccessStatusCode();
        (await auditor.DeleteAsync($"{url}/availability/{dated.Availability.Single().Id}")).EnsureSuccessStatusCode();

        // Their own CV and a new qualification. Changing or removing a qualification is for the office.
        var training = new CvLine(null, "Training", "SMETA refresher", "Sedex", null, null, null, Today.AddDays(-40), null, 16, null, null);
        var withTraining = await (await auditor.PostAsync($"{url}/cv", Form(training))).ReadAsync<AuditorResponse>();
        Assert.Single(withTraining.Cv, e => e.Kind == "Training");
        var qualified = await (await auditor.PostAsync($"{url}/qualifications", Qualification("HIGG", "FEM-77", "proof.pdf"))).ReadAsync<AuditorResponse>();
        var added = qualified.Qualifications.Single(q => q.SchemeCode == "HIGG");
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.DeleteAsync($"{url}/qualifications/{added.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await auditor.PutAsync($"{url}/qualifications/{added.Id}", Qualification("HIGG", "FEM-78", null))).StatusCode);

        async Task<Guid> NewCompanyAsync()
        {
            var (sales, _) = await factory.SignedInAsync(RoleNames.Sales);
            var quotation = await QuotationsTests.SentAsync(sales, operations);
            return quotation.Summary.CompanyId;
        }
    }

    private static string Unique(string prefix) => $"{prefix}.{Guid.NewGuid():N}@auditors.example";

    private static QualificationLine Line(string scheme, int daysLeft = 400) =>
        new(null, scheme, $"REG-{Random.Shared.Next(10000, 99999)}", Today.AddDays(daysLeft - 730), Today.AddDays(daysLeft), null);

    private static CvLine Education() =>
        new(null, "Education", "B.Tech Textile Technology", "Sample University, Erode", "Bachelor\u2019s degree", "72%", Today.Year - 9, null, null, null, null, null);

    /// <summary>Signs in as the auditor behind the request and accepts the code of conduct, as they would at their first sign-in.</summary>
    /// <summary>Signs the auditor in and accepts the code of conduct. Returns the auditor's own client.</summary>
    internal static async Task<HttpClient> AcceptConductAsync(CrmApiFactory factory, AuditorRequest request)
    {
        await factory.ActivateAsync(request.Email!);
        var auditor = await factory.SignedInAsAsync(request.Email!);
        (await auditor.PostAsJsonAsync($"{Conduct}/accept", new AcceptConductRequest(request.FullName, true)))
            .EnsureSuccessStatusCode();
        return auditor;
    }

    internal static AuditorRequest Contract(Guid firmId) =>
        External() with { Employment = "Contract", FirmId = firmId, ContractFrom = Today, ContractTo = Today.AddDays(200) };

    internal static AuditorRequest External() => new(
        "Anitha Joseph", "Freelancer", null, null, null, "Erode", "+91 98840 31507", Unique("anitha"), ["English", "Tamil"], ["South India"],
        [Line("SMETA")], [Education()], "PerDay", 9000, Today, Today.AddDays(365), "AABCN4821K", false, false, false, "Sample Bank", "SMPL0001184", "50100223318", []);

    internal static AuditorRequest Internal() => new(
        "Vignesh Kumar", "FullTime", null, null, null, "Coimbatore", "+91 98840 31536", Unique("vignesh"), ["English", "Tamil", "Hindi"], ["South India"],
        [Line("SMETA")], [Education()], null, 6200, null, null, null, false, false, false, null, null, null, []);

    internal static MultipartFormDataContent Form(object request, params (string Key, string FileName)[] files) =>
        EnrollmentsTests.Form(request, files);

    private static MultipartFormDataContent PastAudit(
        string client, string scheme, DateOnly on, string manDays, string role, string? fileName = null) => Fields(
        fileName, ("client", client), ("schemeCode", scheme), ("auditedOn", on.ToString("yyyy-MM-dd")), ("manDays", manDays), ("role", role));

    private static MultipartFormDataContent Fields(string? fileName, params (string Name, string? Value)[] fields)
    {
        var form = new MultipartFormDataContent();
        foreach (var (name, value) in fields)
        {
            if (value is not null)
            {
                form.Add(new StringContent(value), name);
            }
        }

        if (fileName is not null)
        {
            var file = new ByteArrayContent(Encoding.UTF8.GetBytes("%PDF-test"));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(file, "file", fileName);
        }

        return form;
    }

    private static MultipartFormDataContent Firm(
        string name, string status = "Active", string phone = "+91 44 5550 0118", string email = "ops@southline.example", DateOnly? to = null,
        string? fileName = null) => Fields(
        fileName, ("name", name), ("city", "Chennai"), ("taxId", "33ACNFS2218R1ZF"), ("contactName", "Ramya Iyer"), ("phone", phone), ("email", email),
        ("status", status), ("contractFrom", Today.ToString("yyyy-MM-dd")), ("contractTo", (to ?? Today.AddDays(365)).ToString("yyyy-MM-dd")));

    private static MultipartFormDataContent Qualification(string scheme, string registration, string? fileName, DateOnly? to = null) => Fields(
        fileName, ("schemeCode", scheme), ("registrationNumber", registration), ("validFrom", Today.AddDays(-365).ToString("yyyy-MM-dd")),
        ("validTo", (to ?? Today.AddDays(365)).ToString("yyyy-MM-dd")));
}
