using Crm.Auditors.Application.Abstractions;
using Crm.Auditors.Contracts;
using Crm.Auditors.Domain;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Directory;
using Crm.Portals.Contracts;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;
using Crm.SharedKernel.Security;
using FluentValidation;
using ICompanyDirectory = Crm.Clients.Contracts.ICompanyDirectory;

namespace Crm.Auditors.Application;

/// <summary>
/// The auditor pool: full-time, freelance and contract auditors, with their qualifications,
/// CV, terms, onboarding, conflicts and availability (SRS FR-ADR-01 to 06).
/// </summary>
public sealed class AuditorService(
    IAuditorRepository auditors,
    IAuditFirmRepository firms,
    IAuditorsUnitOfWork unitOfWork,
    AuditorAccess access,
    AuditorReader reader,
    IAuditorLogins logins,
    ISchemeDirectory schemes,
    ICompanyDirectory companies,
    IValidator<AuditorRequest> validator,
    IValidator<QualificationLine> qualificationValidator,
    IFileStore files,
    IFieldProtector protector,
    IAuditTrail audit)
{
    public const string IdFileKey = "idFile";
    internal const string EntityType = "Auditor";

    public async Task<AuditorListResponse> ListAsync(CancellationToken cancellationToken)
    {
        if (!await access.MayReadAsync(cancellationToken))
        {
            return new AuditorListResponse([], false, false);
        }

        var names = await reader.NamesAsync(cancellationToken);
        return new AuditorListResponse(
            [.. (await auditors.ListAsync(cancellationToken)).Select(a => AuditorReader.ToListItem(a, names))],
            await access.MayCreateAsync(cancellationToken),
            await access.MayUpdateAsync(cancellationToken));
    }

    public async Task<AuditorOptionsResponse> OptionsAsync(CancellationToken cancellationToken)
    {
        var mayRead = await access.MayReadAsync(cancellationToken);

        // An auditor needs the clients' names to declare a conflict of interest.
        var seesCompanies = mayRead || await access.HoldsOwnAsync(Permissions.AuditorPool.Read, cancellationToken);
        return new AuditorOptionsResponse(
            [.. AuditorLists.Cities.Keys.Order(StringComparer.Ordinal)],
            AuditorLists.Languages,
            AuditorLists.Regions,
            AuditorLists.LeaveTypes,
            AuditorLists.EducationLevels,
            PastAudit.Roles,
            [.. (await schemes.ListAsync(cancellationToken)).Where(s => s.IsLive).Select(s => new SchemeOption(s.Code, s.Name))],
            mayRead
                ? [.. (await firms.ListAsync(cancellationToken)).Where(f => f.Status == FirmStatus.Active).Select(f => new FirmOption(f.Id, f.Name, f.City))]
                : [],
            seesCompanies ? [.. (await companies.ListAsync(cancellationToken)).Select(c => new CompanyOption(c.Id, c.Name))] : [],
            access.Today);
    }

    public async Task<Result<AuditorResponse>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var auditor = await reader.FindForReadAsync(id, cancellationToken);
        return auditor is null ? AuditorsErrors.AuditorNotFound : await reader.ToResponseAsync(auditor, cancellationToken);
    }

    public Task<Result<AuditorResponse>> CreateAsync(
        AuditorRequest request, IReadOnlyDictionary<string, UploadFile> uploads, CancellationToken cancellationToken) =>
        SaveAsync(null, request, uploads, cancellationToken);

    public Task<Result<AuditorResponse>> UpdateAsync(
        Guid id, AuditorRequest request, IReadOnlyDictionary<string, UploadFile> uploads, CancellationToken cancellationToken) =>
        SaveAsync(id, request, uploads, cancellationToken);

    public async Task<Result<AuditorResponse>> EndAsync(Guid id, ReasonRequest request, CancellationToken cancellationToken)
    {
        var (auditor, error) = await reader.FindForUpdateAsync(id, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        auditor!.End(request.Reason, access.Today);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (auditor.UserId is { } userId)
        {
            await logins.EndAsync(userId, access.UserId, cancellationToken);
        }

        await audit.WriteAsync(
            new AuditRecord("Update", EntityType, auditor.FullName, auditor.Id, "Engagement ended, access removed.", request.Reason.Trim()), cancellationToken);
        return await reader.ToResponseAsync(auditor, cancellationToken);
    }

    public async Task<Result<AuditorResponse>> CompleteStepAsync(Guid id, string step, CancellationToken cancellationToken)
    {
        var (auditor, error) = await reader.FindForUpdateAsync(id, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        if (!Rules.IsName<OnboardingStep>(step) || !auditor!.CompleteStep(Enum.Parse<OnboardingStep>(step)))
        {
            return AuditorsErrors.StepNotOpen;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Approve", EntityType, auditor.FullName, auditor.Id, $"Onboarding step completed: {step}."), cancellationToken);
        return await reader.ToResponseAsync(auditor, cancellationToken);
    }

    /// <summary>Adds a qualification, or changes one. A new one needs its proof.</summary>
    public async Task<Result<AuditorResponse>> SaveQualificationAsync(
        Guid id, Guid? qualificationId, QualificationLine line, UploadFile? proof, CancellationToken cancellationToken)
    {
        // An auditor may add a qualification of their own. Changing one is for the office.
        var (auditor, error) = await reader.FindForUpdateAsync(id, cancellationToken, ownToo: qualificationId is null);
        if (error is not null)
        {
            return error;
        }

        var qualification = qualificationId is null ? null : auditor!.Qualifications.SingleOrDefault(q => q.Id == qualificationId);
        if (qualificationId is not null && qualification is null)
        {
            return AuditorsErrors.QualificationNotFound;
        }

        var checkedLine = await qualificationValidator.ValidateAsync(line, cancellationToken);
        if (!checkedLine.IsValid)
        {
            return AuditorsErrors.Invalid(checkedLine.ByField());
        }

        if (!await SchemeExistsAsync(line.SchemeCode!, cancellationToken))
        {
            return AuditorsErrors.Field("auditors.scheme_unknown", "schemeCode", "Choose a scheme.");
        }

        if (proof is null && qualification is null)
        {
            return AuditorsErrors.Field("auditors.proof_required", "file", "Choose the proof document.");
        }

        if (proof is not null && UploadRules.Check(proof, "file") is { } badFile)
        {
            return badFile;
        }

        var details = new QualificationDetails(line.SchemeCode!, line.RegistrationNumber!, line.ValidFrom!.Value, line.ValidTo!.Value);
        var replaced = proof is null ? null : qualification?.ProofFileId;
        var stored = proof is null ? null : await files.StoreAsync(proof, cancellationToken);
        if (qualification is null)
        {
            auditor!.AddQualification(details, stored, access.Now);
        }
        else
        {
            qualification.Update(details, stored);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (replaced is { } old)
        {
            await files.DeleteAsync(old, cancellationToken);
        }

        await audit.WriteAsync(
            new AuditRecord("Update", EntityType, auditor!.FullName, auditor.Id, $"Qualification saved: {details.SchemeCode}."), cancellationToken);
        return await reader.ToResponseAsync(auditor, cancellationToken);
    }

    public async Task<Result<AuditorResponse>> RemoveQualificationAsync(Guid id, Guid qualificationId, CancellationToken cancellationToken)
    {
        var (auditor, error) = await reader.FindForUpdateAsync(id, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        var removed = auditor!.RemoveQualification(qualificationId);
        if (removed is null)
        {
            return AuditorsErrors.QualificationNotFound;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (removed.ProofFileId is { } fileId)
        {
            await files.DeleteAsync(fileId, cancellationToken);
        }

        await audit.WriteAsync(
            new AuditRecord("Update", EntityType, auditor.FullName, auditor.Id, $"Qualification removed: {removed.SchemeCode}."), cancellationToken);
        return await reader.ToResponseAsync(auditor, cancellationToken);
    }

    /// <summary>The certificate behind a qualification, for anyone who reads the pool.</summary>
    public async Task<Result<StoredFileContent>> OpenProofAsync(Guid id, Guid qualificationId, CancellationToken cancellationToken)
    {
        var auditor = await reader.FindForReadAsync(id, cancellationToken);
        if (auditor is null)
        {
            return AuditorsErrors.AuditorNotFound;
        }

        var qualification = auditor.Qualifications.SingleOrDefault(q => q.Id == qualificationId);
        if (qualification is null)
        {
            return AuditorsErrors.QualificationNotFound;
        }

        var content = qualification.ProofFileId is { } fileId ? await files.OpenAsync(fileId, cancellationToken) : null;
        if (content is null)
        {
            return AuditorsErrors.FileMissing;
        }

        await audit.WriteAsync(
            new AuditRecord("File view", EntityType, auditor.FullName, auditor.Id, $"Opened {qualification.ProofFileName}."), cancellationToken);
        return content;
    }

    public async Task<Result<AuditorResponse>> AddAvailabilityAsync(Guid id, AvailabilityRequest request, CancellationToken cancellationToken)
    {
        var (auditor, error) = await reader.FindForUpdateAsync(id, cancellationToken, ownToo: true);
        if (error is not null)
        {
            return error;
        }

        var kind = Enum.Parse<AvailabilityKind>(request.Kind!);
        if (kind == AvailabilityKind.Available && !auditor!.IsExternal)
        {
            return AuditorsErrors.Field("auditors.availability_internal", "kind", "Employees are available on working days, so only leave is recorded.");
        }

        // The office may record the past and correct overlaps. An auditor plans ahead.
        if (!await access.MayUpdateAsync(cancellationToken))
        {
            if (request.From!.Value < access.Today)
            {
                return AuditorsErrors.Field("auditors.availability_past", "from", "Choose dates from today onwards.");
            }

            if (auditor!.OverlapsAvailability(kind, request.From.Value, request.To!.Value))
            {
                return AuditorsErrors.Field("auditors.availability_overlap", "from", "These overlap dates you already added.");
            }
        }

        var label = kind == AvailabilityKind.Leave ? request.Label! : string.Empty;
        auditor!.AddAvailability(kind, label, request.From!.Value, request.To!.Value, access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Update", EntityType, auditor.FullName, auditor.Id, kind == AvailabilityKind.Leave ? "Leave added." : "Availability added."),
            cancellationToken);
        return await reader.ToResponseAsync(auditor, cancellationToken);
    }

    public async Task<Result<AuditorResponse>> RemoveAvailabilityAsync(Guid id, Guid periodId, CancellationToken cancellationToken)
    {
        var (auditor, error) = await reader.FindForUpdateAsync(id, cancellationToken, ownToo: true);
        if (error is not null)
        {
            return error;
        }

        if (!auditor!.RemoveAvailability(periodId))
        {
            return AuditorsErrors.PeriodNotFound;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, auditor.FullName, auditor.Id, "Dates removed."), cancellationToken);
        return await reader.ToResponseAsync(auditor, cancellationToken);
    }

    /// <summary>Shows one masked value in full. The reason is written to the audit log.</summary>
    public async Task<Result<RevealResponse>> RevealAsync(Guid id, RevealRequest request, CancellationToken cancellationToken)
    {
        var auditor = await reader.FindForReadAsync(id, cancellationToken);
        if (auditor is null)
        {
            return AuditorsErrors.AuditorNotFound;
        }

        var allowed = request.Field switch
        {
            "pan" => await access.MaySeeBankAsync(cancellationToken),
            "account" => await access.MayAsync(Permissions.AuditorPool.ReadBankDetails, cancellationToken),
            _ => await access.MayUpdateAsync(cancellationToken),
        };
        if (!allowed)
        {
            return AuditorsErrors.NotAllowed;
        }

        var (value, what) = request.Field switch
        {
            "phone" => (auditor.Phone, "phone number"),
            "email" => (auditor.Email, "email"),
            "pan" => (auditor.ProtectedPan is { } pan ? protector.Unprotect(pan) : null, "PAN"),
            _ => (auditor.ProtectedAccountNumber is { } account ? protector.Unprotect(account) : null, "bank account number"),
        };
        if (string.IsNullOrEmpty(value))
        {
            return AuditorsErrors.FileMissing with { Message = "Nothing is stored for this." };
        }

        await audit.WriteAsync(
            new AuditRecord("Reveal", EntityType, auditor.FullName, auditor.Id, $"Showed the {what} in full.", request.Reason.Trim()), cancellationToken);
        return new RevealResponse(value);
    }

    /// <summary>The identity document. Opening it needs a reason, which is written to the audit log.</summary>
    public async Task<Result<StoredFileContent>> OpenIdDocumentAsync(Guid id, ReasonRequest request, CancellationToken cancellationToken)
    {
        if (!await access.MayAsync(Permissions.AuditorPool.ReadKyc, cancellationToken))
        {
            return AuditorsErrors.NotAllowed;
        }

        var auditor = await auditors.FindAsync(id, cancellationToken);
        if (auditor is null)
        {
            return AuditorsErrors.AuditorNotFound;
        }

        var content = auditor.IdFileId is { } fileId ? await files.OpenAsync(fileId, cancellationToken) : null;
        if (content is null)
        {
            return AuditorsErrors.FileMissing;
        }

        await audit.WriteAsync(
            new AuditRecord("File view", EntityType, auditor.FullName, auditor.Id, $"Opened {auditor.IdFileName}.", request.Reason.Trim()),
            cancellationToken);
        return content;
    }

    private async Task<Result<AuditorResponse>> SaveAsync(
        Guid? id, AuditorRequest request, IReadOnlyDictionary<string, UploadFile> uploads, CancellationToken cancellationToken)
    {
        Auditor? auditor = null;
        if (id is null)
        {
            if (!await access.MayCreateAsync(cancellationToken))
            {
                return AuditorsErrors.NotAllowed;
            }
        }
        else
        {
            (auditor, var error) = await reader.FindForUpdateAsync(id.Value, cancellationToken);
            if (error is not null)
            {
                return error;
            }
        }

        var checkedRequest = await validator.ValidateAsync(request, cancellationToken);
        if (!checkedRequest.IsValid)
        {
            return AuditorsErrors.Invalid(checkedRequest.ByField());
        }

        var phone = MaskedInput.Resolve(request.Phone, auditor?.Phone, PersonalData.MaskPhone);
        var email = MaskedInput.Resolve(request.Email, auditor?.Email, PersonalData.MaskEmail);
        if (phone is null || email is null)
        {
            return AuditorsErrors.Field("auditors.masked_value", phone is null ? "Phone" : "Email", "Enter the full value, not the masked one.");
        }

        if (await auditors.EmailTakenAsync(email.ToLowerInvariant(), id, cancellationToken)
            || await logins.EmailTakenAsync(email, auditor?.UserId, cancellationToken))
        {
            return AuditorsErrors.Field("auditors.email_taken", "Email", "Another user already has this email.");
        }

        var employment = Enum.Parse<EmploymentType>(request.Employment!);
        var external = employment != EmploymentType.FullTime;
        var firmId = employment == EmploymentType.Contract ? request.FirmId : null;
        if (await CheckFirmAsync(firmId, auditor, cancellationToken) is { } badFirm)
        {
            return badFirm;
        }

        if (external && CheckExternal(request, auditor) is { } invalid)
        {
            return invalid;
        }

        var cv = request.Cv ?? [];
        if (CheckCv(cv, auditor, uploads) is { } badCv)
        {
            return badCv;
        }

        var lines = request.Qualifications!;
        if (await CheckQualificationsAsync(lines, auditor, uploads, cancellationToken) is { } badLine)
        {
            return badLine;
        }

        uploads.TryGetValue(IdFileKey, out var idFile);
        if (idFile is not null && UploadRules.Check(idFile, "IdFile") is { } badId)
        {
            return badId;
        }

        var conflicts = request.Conflicts ?? [];
        var known = await companies.GetNamesAsync([.. conflicts.Select(c => c.CompanyId).Distinct()], cancellationToken);
        for (var index = 0; index < conflicts.Count; index++)
        {
            if (!known.ContainsKey(conflicts[index].CompanyId))
            {
                return AuditorsErrors.Field("auditors.company_unknown", $"Conflicts[{index}].CompanyId", "Choose a company.");
            }
        }

        // Everything is checked. From here on files are stored and the record changes.
        var keepsBank = external && KeepsBank(request, auditor);
        var (latitude, longitude) = AuditorLists.Cities[request.BaseCity!];
        var profile = new AuditorProfile(
            request.FullName!, employment, firmId, request.ContractFrom, request.ContractTo, request.BaseCity!, latitude, longitude, phone, email,
            request.Languages!, request.Regions!);
        var fee = new AuditorFee(
            external ? Enum.Parse<FeeBasis>(request.FeeBasis!) : FeeBasis.PerDay, request.Rate!.Value, request.RateValidFrom, request.RateValidTo);
        List<Guid> replacedFiles = [];
        if (auditor is null)
        {
            auditor = Auditor.Create(profile, fee, access.UserId, access.Today, access.Now);
            auditors.Add(auditor);
        }
        else
        {
            auditor.Update(profile, fee);
        }

        if (external)
        {
            if (!string.IsNullOrWhiteSpace(request.Pan))
            {
                auditor.SetPan(Protect(request.Pan.Trim().ToUpperInvariant()));
            }

            if (!keepsBank)
            {
                auditor.SetBank(
                    request.BankName!, request.Ifsc!, string.IsNullOrWhiteSpace(request.AccountNumber) ? null : Protect(request.AccountNumber.Trim()));
            }

            auditor.SetOnboarding(request.KycVerified, request.TermsSigned, request.NdaSigned);
            if (idFile is not null)
            {
                if (auditor.IdFileId is { } oldId)
                {
                    replacedFiles.Add(oldId);
                }

                auditor.SetIdDocument(await files.StoreAsync(idFile, cancellationToken));
            }
        }

        foreach (var gone in auditor.Qualifications.Where(q => lines.All(l => l.Id != q.Id)).ToList())
        {
            auditor.RemoveQualification(gone.Id);
            if (gone.ProofFileId is { } proofId)
            {
                replacedFiles.Add(proofId);
            }
        }

        foreach (var line in lines)
        {
            var details = new QualificationDetails(line.SchemeCode!, line.RegistrationNumber!, line.ValidFrom!.Value, line.ValidTo!.Value);
            var proof = line.FileKey is { Length: > 0 } key && uploads.TryGetValue(key, out var file)
                ? await files.StoreAsync(file, cancellationToken)
                : null;
            if (line.Id is null)
            {
                auditor.AddQualification(details, proof, access.Now);
                continue;
            }

            var existing = auditor.Qualifications.Single(q => q.Id == line.Id);
            if (proof is not null && existing.ProofFileId is { } oldProof)
            {
                replacedFiles.Add(oldProof);
            }

            existing.Update(details, proof);
        }

        foreach (var gone in auditor.Cv.Where(e => cv.All(l => l.Id != e.Id)).ToList())
        {
            auditor.RemoveCv(gone.Id);
            if (gone.FileId is { } goneFile)
            {
                replacedFiles.Add(goneFile);
            }
        }

        foreach (var line in cv)
        {
            var certificate = line.FileKey is { Length: > 0 } key && uploads.TryGetValue(key, out var file)
                ? await files.StoreAsync(file, cancellationToken)
                : null;
            if (line.Id is null)
            {
                auditor.AddCv(line.ToDetails(), certificate, access.Now);
                continue;
            }

            var existing = auditor.Cv.Single(e => e.Id == line.Id);
            if (certificate is not null && existing.FileId is { } oldFile)
            {
                replacedFiles.Add(oldFile);
            }

            existing.Update(line.ToDetails(), certificate);
        }

        auditor.SetConflicts([.. conflicts.Select(c => (c.CompanyId, c.Reason!))], access.Today, access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        foreach (var fileId in replacedFiles)
        {
            await files.DeleteAsync(fileId, cancellationToken);
        }

        await SyncLoginAsync(auditor, cancellationToken);
        await audit.WriteAsync(new AuditRecord(id is null ? "Create" : "Update", EntityType, auditor.FullName, auditor.Id, "Auditor saved."), cancellationToken);
        return await reader.ToResponseAsync(auditor, cancellationToken);
    }

    /// <summary>
    /// The auditor has a sign-in account from the day they are added. It is created without an
    /// invitation, which an administrator sends from the users page.
    /// </summary>
    private async Task SyncLoginAsync(Auditor auditor, CancellationToken cancellationToken)
    {
        var login = new AuditorLogin(auditor.Email, auditor.FullName, auditor.IsExternal);
        if (auditor.UserId is { } userId)
        {
            await logins.UpdateAsync(userId, login, access.UserId, cancellationToken);
            return;
        }

        if (await logins.CreateAsync(login, access.UserId, cancellationToken) is { } created)
        {
            auditor.LinkUser(created);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>A contract can be through a firm, which must then be a live one.</summary>
    private async Task<Error?> CheckFirmAsync(Guid? firmId, Auditor? auditor, CancellationToken cancellationToken)
    {
        if (firmId is not { } chosen || chosen == auditor?.FirmId)
        {
            return null;
        }

        var firm = await firms.FindAsync(chosen, cancellationToken);
        return firm is null || firm.Status != FirmStatus.Active
            ? AuditorsErrors.Field("auditors.firm_unknown", "FirmId", "Choose an active audit firm, or leave this empty for a direct contract.")
            : null;
    }

    /// <summary>CV lines that are being kept must exist, their certificates must be usable, and nobody passed a course in the future.</summary>
    private Error? CheckCv(IReadOnlyList<CvLine> lines, Auditor? auditor, IReadOnlyDictionary<string, UploadFile> uploads)
    {
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            if (line.Id is { } lineId && auditor?.Cv.Any(e => e.Id == lineId && e.Kind.ToString() == line.Kind) != true)
            {
                return AuditorsErrors.CvEntryNotFound;
            }

            if (line.Year > access.Today.Year)
            {
                return AuditorsErrors.Field("auditors.cv_year", $"Cv[{index}].Year", $"Enter a year from {CvEntry.FirstYear} to {access.Today.Year}.");
            }

            if (line.FileKey is { Length: > 0 } key)
            {
                if (!uploads.TryGetValue(key, out var file))
                {
                    return AuditorsErrors.Field("files.missing", $"Cv[{index}].File", "The certificate did not arrive. Choose it again.");
                }

                if (UploadRules.Check(file, $"Cv[{index}].File") is { } badFile)
                {
                    return badFile;
                }
            }
        }

        return null;
    }

    /// <summary>What only an external auditor needs: a PAN and bank details on file.</summary>
    private static Error? CheckExternal(AuditorRequest request, Auditor? auditor)
    {
        if (string.IsNullOrWhiteSpace(request.Pan) && auditor?.ProtectedPan is null)
        {
            return AuditorsErrors.Field("auditors.pan_required", "Pan", "Enter the PAN.");
        }

        if (KeepsBank(request, auditor))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(request.BankName))
        {
            return AuditorsErrors.Field("auditors.bank_required", "BankName", "Enter the bank name.");
        }

        if (string.IsNullOrWhiteSpace(request.Ifsc))
        {
            return AuditorsErrors.Field("auditors.ifsc_required", "Ifsc", "Enter the IFSC.");
        }

        return string.IsNullOrWhiteSpace(request.AccountNumber) && auditor?.ProtectedAccountNumber is null
            ? AuditorsErrors.Field("auditors.account_required", "AccountNumber", "Enter the account number.")
            : null;
    }

    /// <summary>
    /// An edit that sends no bank details leaves those on file alone. That is how someone who
    /// may change the record but not see bank details saves it.
    /// </summary>
    private static bool KeepsBank(AuditorRequest request, Auditor? auditor) =>
        auditor is { IsExternal: true, HasBank: true }
        && string.IsNullOrWhiteSpace(request.BankName) && string.IsNullOrWhiteSpace(request.Ifsc) && string.IsNullOrWhiteSpace(request.AccountNumber);

    private async Task<Error?> CheckQualificationsAsync(
        IReadOnlyList<QualificationLine> lines, Auditor? auditor, IReadOnlyDictionary<string, UploadFile> uploads, CancellationToken cancellationToken)
    {
        var codes = (await schemes.ListAsync(cancellationToken)).Select(s => s.Code).ToHashSet(StringComparer.Ordinal);
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            if (!codes.Contains(line.SchemeCode!))
            {
                return AuditorsErrors.Field("auditors.scheme_unknown", $"Qualifications[{index}].SchemeCode", "Choose a scheme.");
            }

            if (line.Id is { } lineId && auditor?.Qualifications.Any(q => q.Id == lineId) != true)
            {
                return AuditorsErrors.QualificationNotFound;
            }

            if (line.FileKey is { Length: > 0 } key)
            {
                if (!uploads.TryGetValue(key, out var file))
                {
                    return AuditorsErrors.Field("files.missing", $"Qualifications[{index}].File", "The proof did not arrive. Choose it again.");
                }

                if (UploadRules.Check(file, $"Qualifications[{index}].File") is { } badFile)
                {
                    return badFile;
                }
            }
        }

        return null;
    }

    private async Task<bool> SchemeExistsAsync(string code, CancellationToken cancellationToken) =>
        (await schemes.ListAsync(cancellationToken)).Any(s => s.Code == code);

    private ProtectedNumber Protect(string number) => new(protector.Protect(number), number[^Math.Min(4, number.Length)..], number.Length);
}
