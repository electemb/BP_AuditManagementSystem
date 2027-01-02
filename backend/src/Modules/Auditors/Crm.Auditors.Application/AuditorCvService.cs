using Crm.Auditors.Application.Abstractions;
using Crm.Auditors.Contracts;
using Crm.Auditors.Domain;
using Crm.Portals.Contracts;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;
using FluentValidation;

namespace Crm.Auditors.Application;

/// <summary>
/// An auditor's CV one entry at a time (education, training, certifications and experience),
/// and the audits they did before joining the pool.
/// </summary>
public sealed class AuditorCvService(
    AuditorReader reader,
    IAuditorsUnitOfWork unitOfWork,
    AuditorAccess access,
    ISchemeDirectory schemes,
    IValidator<CvLine> cvValidator,
    IValidator<PastAuditRequest> pastAuditValidator,
    IFileStore files,
    IAuditTrail audit)
{
    private const string FileField = "File";

    /// <summary>Adds an entry, or changes one. The kind of an entry never changes.</summary>
    public async Task<Result<AuditorResponse>> SaveAsync(
        Guid id, Guid? entryId, CvLine line, UploadFile? file, CancellationToken cancellationToken)
    {
        var (auditor, error) = await reader.FindForUpdateAsync(id, cancellationToken, ownToo: true);
        if (error is not null)
        {
            return error;
        }

        var entry = entryId is null ? null : auditor!.Cv.SingleOrDefault(e => e.Id == entryId);
        if (entryId is not null && entry is null)
        {
            return AuditorsErrors.CvEntryNotFound;
        }

        line = line with { Kind = entry?.Kind.ToString() ?? line.Kind };
        var checkedLine = await cvValidator.ValidateAsync(line, cancellationToken);
        if (!checkedLine.IsValid)
        {
            return AuditorsErrors.Invalid(checkedLine.ByField());
        }

        if (line.Year > access.Today.Year)
        {
            return AuditorsErrors.Field("auditors.cv_year", nameof(line.Year), $"Enter a year from {CvEntry.FirstYear} to {access.Today.Year}.");
        }

        if (file is not null && UploadRules.Check(file, FileField) is { } badFile)
        {
            return badFile;
        }

        var replaced = file is null ? null : entry?.FileId;
        var stored = file is null ? null : await files.StoreAsync(file, cancellationToken);
        if (entry is null)
        {
            auditor!.AddCv(line.ToDetails(), stored, access.Now);
        }
        else
        {
            entry.Update(line.ToDetails(), stored);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (replaced is { } old)
        {
            await files.DeleteAsync(old, cancellationToken);
        }

        await audit.WriteAsync(
            new AuditRecord("Update", AuditorService.EntityType, auditor!.FullName, auditor.Id, $"{Heading(line.Kind!)} saved."), cancellationToken);
        return await reader.ToResponseAsync(auditor, cancellationToken);
    }

    public async Task<Result<AuditorResponse>> RemoveAsync(Guid id, Guid entryId, CancellationToken cancellationToken)
    {
        var (auditor, error) = await reader.FindForUpdateAsync(id, cancellationToken, ownToo: true);
        if (error is not null)
        {
            return error;
        }

        var entry = auditor!.Cv.SingleOrDefault(e => e.Id == entryId);
        if (entry is null)
        {
            return AuditorsErrors.CvEntryNotFound;
        }

        if (entry.Kind == CvKind.Education && auditor.Cv.Count(e => e.Kind == CvKind.Education) == 1)
        {
            return AuditorsErrors.LastEducation;
        }

        auditor.RemoveCv(entryId);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (entry.FileId is { } fileId)
        {
            await files.DeleteAsync(fileId, cancellationToken);
        }

        await audit.WriteAsync(
            new AuditRecord("Update", AuditorService.EntityType, auditor.FullName, auditor.Id, $"{Heading(entry.Kind.ToString())} removed."),
            cancellationToken);
        return await reader.ToResponseAsync(auditor, cancellationToken);
    }

    /// <summary>The certificate behind a CV entry, for anyone who reads the pool.</summary>
    public async Task<Result<StoredFileContent>> OpenFileAsync(Guid id, Guid entryId, CancellationToken cancellationToken)
    {
        var auditor = await reader.FindForReadAsync(id, cancellationToken);
        if (auditor is null)
        {
            return AuditorsErrors.AuditorNotFound;
        }

        var entry = auditor.Cv.SingleOrDefault(e => e.Id == entryId);
        return entry is null
            ? AuditorsErrors.CvEntryNotFound
            : await OpenAsync(auditor, entry.FileId, entry.FileName, cancellationToken);
    }

    public async Task<Result<AuditorResponse>> AddPastAuditAsync(
        Guid id, PastAuditRequest request, UploadFile? proof, CancellationToken cancellationToken)
    {
        var (auditor, error) = await reader.FindForUpdateAsync(id, cancellationToken, ownToo: true);
        if (error is not null)
        {
            return error;
        }

        var checkedRequest = await pastAuditValidator.ValidateAsync(request, cancellationToken);
        if (!checkedRequest.IsValid)
        {
            return AuditorsErrors.Invalid(checkedRequest.ByField());
        }

        if ((await schemes.ListAsync(cancellationToken)).All(s => s.Code != request.SchemeCode))
        {
            return AuditorsErrors.Field("auditors.scheme_unknown", nameof(request.SchemeCode), "Choose a scheme.");
        }

        if (request.AuditedOn > access.Today)
        {
            return AuditorsErrors.Field("auditors.past_audit_future", nameof(request.AuditedOn), "Choose a day that has passed.");
        }

        if (proof is not null && UploadRules.Check(proof, FileField) is { } badFile)
        {
            return badFile;
        }

        auditor!.AddPastAudit(
            new PastAuditDetails(request.Client!, request.SchemeCode!, request.AuditedOn!.Value, request.ManDays!.Value, request.Role!),
            proof is null ? null : await files.StoreAsync(proof, cancellationToken),
            access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Update", AuditorService.EntityType, auditor.FullName, auditor.Id, "Earlier audit added."), cancellationToken);
        return await reader.ToResponseAsync(auditor, cancellationToken);
    }

    public async Task<Result<StoredFileContent>> OpenPastAuditProofAsync(Guid id, Guid pastAuditId, CancellationToken cancellationToken)
    {
        var auditor = await reader.FindForReadAsync(id, cancellationToken);
        if (auditor is null)
        {
            return AuditorsErrors.AuditorNotFound;
        }

        var past = auditor.PastAudits.SingleOrDefault(p => p.Id == pastAuditId);
        return past is null
            ? AuditorsErrors.FileMissing
            : await OpenAsync(auditor, past.ProofFileId, past.ProofFileName, cancellationToken);
    }

    private async Task<Result<StoredFileContent>> OpenAsync(Auditor auditor, Guid? fileId, string? fileName, CancellationToken cancellationToken)
    {
        var content = fileId is { } stored ? await files.OpenAsync(stored, cancellationToken) : null;
        if (content is null)
        {
            return AuditorsErrors.FileMissing;
        }

        await audit.WriteAsync(
            new AuditRecord("File view", AuditorService.EntityType, auditor.FullName, auditor.Id, $"Opened {fileName}."), cancellationToken);
        return content;
    }

    private static string Heading(string kind) => kind switch
    {
        nameof(CvKind.Education) => "Education",
        nameof(CvKind.Training) => "Other training",
        nameof(CvKind.Certification) => "Professional certification",
        _ => "Work experience",
    };
}
