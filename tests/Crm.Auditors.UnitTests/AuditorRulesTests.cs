using Crm.Auditors.Application;
using Crm.Auditors.Contracts;
using Crm.Auditors.Domain;

namespace Crm.Auditors.UnitTests;

public class AuditorRulesTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2027, 1, 15);
    private static readonly Guid Operations = Guid.NewGuid();
    private static readonly ProtectedNumber Account = new("cipher", "3318", 11);

    [Fact]
    public void An_employee_is_active_at_once_and_keeps_nothing_an_external_auditor_needs()
    {
        var auditor = New(EmploymentType.FullTime, firmId: Guid.NewGuid(), basis: FeeBasis.PerAudit);

        Assert.Equal(AuditorStatus.Active, auditor.Status);
        Assert.Null(auditor.FirmId);
        Assert.Equal(FeeBasis.PerDay, auditor.FeeBasis);
        Assert.True(auditor.OnboardingComplete);
        Assert.False(auditor.CompleteStep(OnboardingStep.Kyc));
        Assert.Equal(Today, auditor.JoinedOn);
        Assert.Equal("priya@blueplanet.example", auditor.Email);
        Assert.Equal(["English", "Tamil"], auditor.Languages);
    }

    [Fact]
    public void An_external_auditor_is_onboarding_until_every_step_is_done()
    {
        var auditor = New(EmploymentType.Freelancer);
        Assert.Equal(AuditorStatus.Onboarding, auditor.Status);

        auditor.SetOnboarding(kycVerified: true, termsSigned: true, ndaSigned: true);
        Assert.Equal(AuditorStatus.Onboarding, auditor.Status);

        auditor.SetBank("Sample Bank", "smpl0001184", Account);
        Assert.Equal(AuditorStatus.Active, auditor.Status);
        Assert.Equal("SMPL0001184", auditor.Ifsc);

        // Editing the bank without a new number keeps the one on file.
        auditor.SetBank("Sample Bank, Erode", "SMPL0001184", null);
        Assert.Equal("3318", auditor.AccountTail);
        Assert.Equal(AuditorStatus.Active, auditor.Status);
    }

    [Fact]
    public void Steps_are_ticked_off_one_at_a_time_and_only_once()
    {
        var auditor = New(EmploymentType.Freelancer);
        auditor.SetBank("Sample Bank", "SMPL0001184", Account);

        Assert.True(auditor.CompleteStep(OnboardingStep.Kyc));
        Assert.False(auditor.CompleteStep(OnboardingStep.Kyc));
        Assert.True(auditor.CompleteStep(OnboardingStep.Terms));
        Assert.Equal(AuditorStatus.Onboarding, auditor.Status);
        Assert.True(auditor.CompleteStep(OnboardingStep.Nda));
        Assert.Equal(AuditorStatus.Active, auditor.Status);
    }

    [Fact]
    public void Moving_to_the_payroll_drops_the_firm_the_bank_and_the_onboarding()
    {
        var auditor = New(EmploymentType.Contract, firmId: Guid.NewGuid());
        auditor.SetPan(new ProtectedNumber("cipher", "821K", 10));
        auditor.SetBank("Sample Bank", "SMPL0001184", Account);
        Assert.NotNull(auditor.FirmId);

        auditor.Update(Profile(EmploymentType.FullTime, auditor.FirmId), new AuditorFee(FeeBasis.PerAudit, 6000, Today, Today.AddDays(90)));

        Assert.Equal(AuditorStatus.Active, auditor.Status);
        Assert.Null(auditor.FirmId);
        Assert.Null(auditor.ContractFrom);
        Assert.Equal(AuditorType.Internal, auditor.Type);
        Assert.Null(auditor.ProtectedPan);
        Assert.False(auditor.HasBank);
        Assert.Null(auditor.RateValidFrom);
    }

    [Fact]
    public void An_ended_engagement_stays_ended()
    {
        var auditor = New(EmploymentType.FullTime);

        Assert.True(auditor.End(" Left the company ", Today));
        Assert.False(auditor.End("Again", Today));
        Assert.Equal(AuditorStatus.Ended, auditor.Status);
        Assert.Equal("Left the company", auditor.EndReason);

        auditor.Update(Profile(EmploymentType.FullTime, null), new AuditorFee(FeeBasis.PerDay, 6000, null, null));
        Assert.Equal(AuditorStatus.Ended, auditor.Status);
    }

    [Fact]
    public void A_qualification_covers_a_period_and_warns_before_it_ends()
    {
        var auditor = New(EmploymentType.FullTime);

        Assert.Null(auditor.AddQualification(new QualificationDetails("SMETA", "RSCA-1", Today, Today), null, Now));
        var qualification = auditor.AddQualification(
            new QualificationDetails("SMETA", " rsca-20711 ", Today.AddDays(-700), Today.AddDays(46)), new StoredDocument(Guid.NewGuid(), "certificate.pdf"), Now)!;

        Assert.Equal("RSCA-20711", qualification.RegistrationNumber);
        Assert.Equal(QualificationStatus.Valid, qualification.StatusOn(Today));
        Assert.Equal(QualificationStatus.Expiring, qualification.StatusOn(Today.AddDays(1)));
        Assert.Equal(QualificationStatus.Expiring, qualification.StatusOn(Today.AddDays(46)));
        Assert.Equal(QualificationStatus.Expired, qualification.StatusOn(Today.AddDays(47)));

        Assert.True(auditor.IsQualifiedFor("SMETA", Today.AddDays(46)));
        Assert.False(auditor.IsQualifiedFor("SMETA", Today.AddDays(47)));
        Assert.False(auditor.IsQualifiedFor("HIGG", Today));

        // A change without a new file keeps the proof.
        Assert.True(qualification.Update(new QualificationDetails("SMETA", "RSCA-20711", Today, Today.AddDays(730)), null));
        Assert.Equal("certificate.pdf", qualification.ProofFileName);
        Assert.NotNull(auditor.RemoveQualification(qualification.Id));
        Assert.Null(auditor.RemoveQualification(qualification.Id));
    }

    [Fact]
    public void An_unchanged_conflict_keeps_the_day_it_was_declared()
    {
        var auditor = New(EmploymentType.FullTime);
        var (tannery, mill) = (Guid.NewGuid(), Guid.NewGuid());
        auditor.SetConflicts([(tannery, "Worked here until 2024")], Today, Now);

        auditor.SetConflicts([(tannery, " Worked here until 2024 "), (mill, "Family member employed"), (mill, "Twice")], Today.AddDays(30), Now);

        Assert.Equal(2, auditor.Conflicts.Count);
        Assert.Equal(Today, auditor.Conflicts.Single(c => c.CompanyId == tannery).DeclaredOn);
        Assert.Equal(Today.AddDays(30), auditor.Conflicts.Single(c => c.CompanyId == mill).DeclaredOn);
        Assert.True(auditor.HasConflictWith(mill));

        auditor.SetConflicts([], Today, Now);
        Assert.False(auditor.HasConflictWith(tannery));
    }

    [Fact]
    public void Leave_blocks_the_days_it_covers()
    {
        var auditor = New(EmploymentType.FullTime);

        Assert.Null(auditor.AddAvailability(AvailabilityKind.Leave, "Annual leave", Today.AddDays(3), Today.AddDays(2), Now));
        var leave = auditor.AddAvailability(AvailabilityKind.Leave, "Annual leave", Today.AddDays(2), Today.AddDays(4), Now)!;
        auditor.AddAvailability(AvailabilityKind.Available, string.Empty, Today, Today.AddDays(90), Now);

        Assert.False(auditor.IsOnLeave(Today.AddDays(1)));
        Assert.True(auditor.IsOnLeave(Today.AddDays(2)));
        Assert.True(auditor.IsOnLeave(Today.AddDays(4)));
        Assert.True(auditor.RemoveAvailability(leave.Id));
        Assert.False(auditor.IsOnLeave(Today.AddDays(2)));
    }

    [Fact]
    public void A_firm_contract_cannot_end_before_it_starts()
    {
        var details = new AuditFirmDetails(
            " Southline Assurance LLP ", "Chennai", "33acnfs2218r1zf", "Ramya Iyer", "+91 44 5550 0118", "Ops@Southline.example",
            FirmStatus.Active, Today, Today.AddDays(365));

        Assert.Null(AuditFirm.Create(details with { ContractTo = Today.AddDays(-1) }, null, Now));
        var firm = AuditFirm.Create(details, new StoredDocument(Guid.NewGuid(), "contract.pdf"), Now)!;
        Assert.Equal("Southline Assurance LLP", firm.Name);
        Assert.Equal("33ACNFS2218R1ZF", firm.TaxId);
        Assert.Equal("ops@southline.example", firm.Email);

        Assert.True(firm.Update(details with { Status = FirmStatus.Ended }, null));
        Assert.Equal("contract.pdf", firm.ContractFileName);
    }

    [Fact]
    public void The_form_is_checked_field_by_field()
    {
        var validator = new AuditorRequestValidator();
        var good = new AuditorRequest(
            "Anitha Joseph", "Freelancer", null, null, null, "Erode", "+91 98840 31507", "anitha@auditors.example", ["English", "Tamil"], ["South India"],
            [new QualificationLine(null, "SMETA", "RSCA-1", Today, Today.AddDays(365), null)],
            [new CvLine(null, "Education", "B.Tech Textile Technology", "Sample University", "Diploma", "72%", 2015, null, null, null, null, null)],
            "PerDay", 9000, null, null, "AABCN4821K", false, false, false, "Sample Bank", "SMPL0001184", "50100223318", []);
        Assert.True(validator.Validate(good).IsValid);

        var bad = validator.Validate(good with
        {
            FullName = " ", BaseCity = "Atlantis", Phone = "12", Email = "nope", Languages = ["Klingon"], Regions = [],
            Qualifications = [new QualificationLine(null, "", "", Today, Today, null)],
            FeeBasis = "Hourly", Rate = 0, Pan = "123", Ifsc = "BAD", AccountNumber = "12ab", BankName = "",
            Conflicts = [new ConflictLine(Guid.Empty, "")],
            Cv =
            [
                new CvLine(null, "Education", "", "Sample University", "Nursery", null, 1900, null, null, null, null, null),
                new CvLine(null, "Experience", "EHS officer", "", null, null, null, Today, Today.AddDays(-1), null, null, null),
                new CvLine(null, "Training", "Worker interviews", "Blue Planet", null, null, null, null, null, -1, null, null),
            ],
        });
        string[] expected =
        [
            "FullName", "BaseCity", "Phone", "Email", "Languages", "Regions", "Qualifications[0].SchemeCode",
            "Qualifications[0].RegistrationNumber", "Qualifications[0].ValidTo", "FeeBasis", "Rate", "Pan", "Ifsc", "AccountNumber",
            "Conflicts[0].CompanyId", "Conflicts[0].Reason",
            "Cv[0].Title", "Cv[0].Level", "Cv[0].Year", "Cv[1].Organisation", "Cv[1].To", "Cv[2].From", "Cv[2].Hours",
        ];
        Assert.Equal(expected.Order(), bad.ByField().Keys.Order());

        // An employee needs no fee basis, PAN or bank. The masked phone of an unchanged record passes.
        var employee = good with { Employment = "FullTime", FeeBasis = null, Pan = null, BankName = null, Ifsc = null, AccountNumber = null, Phone = "+91 98XXXXXX07" };
        Assert.True(validator.Validate(employee).IsValid);
        Assert.Contains("Qualifications", validator.Validate(employee with { Qualifications = [] }).ByField().Keys);

        // At least one education entry, and a contract needs its period.
        Assert.Contains("Education", validator.Validate(employee with { Cv = [] }).ByField().Keys);
        var contract = validator.Validate(good with { Employment = "Contract", ContractFrom = Today, ContractTo = Today.AddDays(-1) });
        Assert.Equal(["ContractTo"], contract.ByField().Keys);
        Assert.Equal(["ContractFrom", "ContractTo"], validator.Validate(good with { Employment = "Contract" }).ByField().Keys.Order());
    }

    [Fact]
    public void A_cv_entry_keeps_only_what_its_kind_uses()
    {
        var auditor = New(EmploymentType.FullTime);
        var details = new CvDetails(CvKind.Training, " Worker interviews ", "Blue Planet", "Diploma", "72%", 2015, Today.AddDays(-30), Today, 8, "Notes");

        var training = auditor.AddCv(details, new StoredDocument(Guid.NewGuid(), "training.pdf"), Now)!;
        Assert.Equal("Worker interviews", training.Title);
        Assert.Equal((null, null, null, null, null), (training.Level, training.Reference, training.Year, training.To, training.Notes));
        Assert.Equal((Today.AddDays(-30), 8m, "training.pdf"), (training.From!.Value, training.Hours!.Value, training.FileName));

        var education = auditor.AddCv(details with { Kind = CvKind.Education }, null, Now)!;
        Assert.Equal(("Diploma", "72%", 2015), (education.Level, education.Reference, education.Year!.Value));
        Assert.Null(education.From);

        Assert.Null(auditor.AddCv(details with { Kind = CvKind.Experience, To = Today.AddDays(-60) }, null, Now));
        Assert.True(training.Update(details with { Title = "Interview techniques" }, null));
        Assert.Equal("training.pdf", training.FileName);
        Assert.Same(training, auditor.RemoveCv(training.Id));
        Assert.Single(auditor.Cv);
    }

    [Fact]
    public void The_code_of_conduct_is_accepted_one_version_at_a_time()
    {
        var auditor = New(EmploymentType.Freelancer);
        Assert.False(auditor.HasAccepted("1.0"));

        auditor.AcceptConduct("1.0", Now);
        Assert.True(auditor.HasAccepted("1.0"));
        Assert.False(auditor.HasAccepted("1.1"));

        var next = CodeOfConduct.Publish(" 1.1 ", [new ConductSection(" Independence ", " Declare any tie. ")], Operations, Today, Now);
        Assert.Equal(("1.1", "Independence", "Declare any tie."), (next.Version, next.Sections[0].Heading, next.Sections[0].Text));
    }

    private static Auditor New(EmploymentType type, Guid? firmId = null, FeeBasis basis = FeeBasis.PerDay) =>
        Auditor.Create(Profile(type, firmId), new AuditorFee(basis, 9000, null, null), Operations, Today, Now);

    private static AuditorProfile Profile(EmploymentType type, Guid? firmId) => new(
        " Priya Raman ", type, firmId, Today, Today.AddDays(365), "Erode", 11.341, 77.7172, "+91 98840 31507", "Priya@BluePlanet.example", ["English", " Tamil", "English"], ["South India"]);
}
