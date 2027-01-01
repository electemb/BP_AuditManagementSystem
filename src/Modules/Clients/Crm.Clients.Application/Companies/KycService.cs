using Crm.Clients.Application.Abstractions;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Companies;
using Crm.Identity.Contracts.Directory;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;
using Crm.SharedKernel.Security;

namespace Crm.Clients.Application.Companies;

/// <summary>What arrives with a KYC upload. <see cref="File"/> is optional when an existing document is edited.</summary>
/// <param name="Number">When editing, the masked number sent back unchanged keeps the stored one.</param>
public sealed record KycUpload(string? Type, string? Number, DateOnly? IssuedOn, DateOnly? ExpiresOn, KycUploadFile? File);

public sealed record KycUploadFile(Stream Content, string FileName, string ContentType, long Size);

/// <summary>A company's KYC documents: stored encrypted, opened with a reason, verified by Operations.</summary>
public sealed class KycService(
    ICompanyRepository companies,
    IClientsUnitOfWork unitOfWork,
    ClientAccess access,
    IUserLookup users,
    IFileStore files,
    IFieldProtector protector,
    IAuditTrail audit)
{
    public const long MaxFileBytes = 10 * 1024 * 1024;
    private const string EntityType = "KYC document";
    private static readonly string[] AllowedExtensions = [".pdf", ".jpg", ".jpeg", ".png"];

    public async Task<Result<KycDocumentResponse>> SaveAsync(
        Guid companyId, Guid? documentId, KycUpload upload, CancellationToken cancellationToken)
    {
        var company = await companies.FindAsync(companyId, cancellationToken);
        if (company is null)
        {
            return ClientsErrors.CompanyNotFound;
        }

        var document = documentId is null ? null : company.KycDocuments.SingleOrDefault(d => d.Id == documentId);
        if (documentId is not null && document is null)
        {
            return ClientsErrors.DocumentNotFound;
        }

        if (Validate(upload, document) is { } invalid)
        {
            return invalid;
        }

        var details = BuildDetails(upload, document);

        KycFile? file = null;
        Guid? replacedFileId = null;
        if (upload.File is { } incoming)
        {
            var stored = await files.SaveAsync(incoming.Content, incoming.FileName, incoming.ContentType, cancellationToken);
            file = new KycFile(stored.Id, stored.FileName);
            replacedFileId = document?.FileId;
        }

        if (document is null)
        {
            document = company.AddKycDocument(details, file!, access.UserId, access.Now);
        }
        else
        {
            document.Replace(details, file);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (replacedFileId is { } old)
        {
            await files.DeleteAsync(old, cancellationToken);
        }

        await audit.WriteAsync(
            new AuditRecord(documentId is null ? "Create" : "Update", EntityType, Name(document, company), document.Id), cancellationToken);
        return await ToResponseAsync(document, cancellationToken);
    }

    /// <summary>Checks a new document without saving anything.</summary>
    internal Error? Check(KycUpload upload) => Validate(upload, null);

    /// <summary>Stores the file and adds the document to the company. The caller saves the company.</summary>
    internal async Task<KycDocument> AttachAsync(Company company, KycUpload upload, Guid uploadedBy, CancellationToken cancellationToken)
    {
        var incoming = upload.File ?? throw new InvalidOperationException("A new KYC document needs a file.");
        var stored = await files.SaveAsync(incoming.Content, incoming.FileName, incoming.ContentType, cancellationToken);
        return company.AddKycDocument(BuildDetails(upload, null), new KycFile(stored.Id, stored.FileName), uploadedBy, access.Now);
    }

    public async Task<Result<KycDocumentResponse>> VerifyAsync(Guid companyId, Guid documentId, CancellationToken cancellationToken)
    {
        var (company, document, error) = await FindAsync(companyId, documentId, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        document!.Verify(access.UserId, access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Approve", EntityType, Name(document, company!), document.Id, "Marked as verified."), cancellationToken);
        return await ToResponseAsync(document, cancellationToken);
    }

    public async Task<Result<RevealResponse>> RevealNumberAsync(
        Guid companyId, Guid documentId, ReasonRequest request, CancellationToken cancellationToken)
    {
        var (company, document, error) = await FindForOpeningAsync(companyId, documentId, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        await audit.WriteAsync(
            new AuditRecord("Reveal", EntityType, Name(document!, company!), document!.Id, "Showed the document number in full.", request.Reason.Trim()),
            cancellationToken);
        return new RevealResponse(protector.Unprotect(document.ProtectedNumber));
    }

    /// <summary>The stored file. Opening it needs a reason, which is written to the audit log.</summary>
    public async Task<Result<StoredFileContent>> OpenAsync(
        Guid companyId, Guid documentId, ReasonRequest request, CancellationToken cancellationToken)
    {
        var (company, document, error) = await FindForOpeningAsync(companyId, documentId, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        var content = await files.OpenAsync(document!.FileId, cancellationToken);
        if (content is null)
        {
            return ClientsErrors.FileMissing;
        }

        await audit.WriteAsync(
            new AuditRecord("File view", EntityType, Name(document, company!), document.Id, $"Opened {document.FileName}.", request.Reason.Trim()),
            cancellationToken);
        return content;
    }

    public async Task<Result> DeleteAsync(Guid companyId, Guid documentId, ReasonRequest request, CancellationToken cancellationToken)
    {
        var (company, document, error) = await FindAsync(companyId, documentId, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        company!.RemoveKycDocument(documentId);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await files.DeleteAsync(document!.FileId, cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Delete", EntityType, Name(document, company), documentId, Reason: request.Reason.Trim()), cancellationToken);
        return Result.Success();
    }

    internal static KycDocumentResponse ToResponse(KycDocument document, IReadOnlyDictionary<Guid, string> names, DateOnly today) => new(
        document.Id, document.Type, document.FileName, Mask(document), document.IssuedOn, document.ExpiresOn,
        document.VerifiedBy is { } by ? names.GetValueOrDefault(by) : null, document.VerifiedAt, document.StatusOn(today).ToString());

    private static string Mask(KycDocument document) =>
        new string('X', Math.Max(0, document.NumberLength - document.NumberTail.Length)) + document.NumberTail;

    private KycDocumentDetails BuildDetails(KycUpload upload, KycDocument? existing)
    {
        var number = upload.Number!.Trim().ToUpperInvariant();
        var keepsNumber = existing is not null && number == Mask(existing);
        return new KycDocumentDetails(
            upload.Type!,
            keepsNumber ? existing!.ProtectedNumber : protector.Protect(number),
            keepsNumber ? existing!.NumberTail : number[^Math.Min(4, number.Length)..],
            keepsNumber ? existing!.NumberLength : number.Length,
            upload.IssuedOn,
            upload.ExpiresOn);
    }

    private static string Name(KycDocument document, Company company) => $"{document.Type}, {company.TradeName}";

    private Error? Validate(KycUpload upload, KycDocument? existing)
    {
        if (string.IsNullOrWhiteSpace(upload.Type) || !ClientLists.KycDocumentTypes.Contains(upload.Type))
        {
            return ClientsErrors.Field("kyc.type_required", "type", "Choose a document type.");
        }

        var number = upload.Number?.Trim().ToUpperInvariant() ?? string.Empty;
        var keepsNumber = existing is not null && number == Mask(existing);
        if (number.Length is 0 or > 60)
        {
            return ClientsErrors.Field("kyc.number_required", "number", "Enter the document number.");
        }

        if (!keepsNumber && upload.Type == ClientLists.Pan && !System.Text.RegularExpressions.Regex.IsMatch(number, Rules.PanPattern))
        {
            return ClientsErrors.Field("kyc.pan_invalid", "number", "A PAN has 10 characters, like AABCN4821K.");
        }

        if (upload.IssuedOn is { } issued && issued > access.Today)
        {
            return ClientsErrors.Field("kyc.issued_in_future", "issuedOn", "The issue date cannot be in the future.");
        }

        if (upload.Type == ClientLists.EnvironmentalPermit && upload.ExpiresOn is null)
        {
            return ClientsErrors.Field("kyc.expiry_required", "expiresOn", "An environmental permit needs an expiry date.");
        }

        if (upload is { IssuedOn: { } from, ExpiresOn: { } until } && until <= from)
        {
            return ClientsErrors.Field("kyc.expiry_before_issue", "expiresOn", "The expiry date must be after the issue date.");
        }

        if (upload.File is null)
        {
            return existing is null ? ClientsErrors.Field("kyc.file_required", "file", "Choose the file to upload.") : null;
        }

        if (upload.File.Size is 0 or > MaxFileBytes)
        {
            return ClientsErrors.Field("kyc.file_size", "file", "The file must be 10 MB or smaller, and not empty.");
        }

        return AllowedExtensions.Contains(Path.GetExtension(upload.File.FileName).ToLowerInvariant())
            ? null
            : ClientsErrors.Field("kyc.file_type", "file", "Upload a PDF, JPG or PNG file.");
    }

    private async Task<(Company? Company, KycDocument? Document, Error? Error)> FindAsync(
        Guid companyId, Guid documentId, CancellationToken cancellationToken)
    {
        var company = await companies.FindAsync(companyId, cancellationToken);
        var document = company?.KycDocuments.SingleOrDefault(d => d.Id == documentId);
        return company is null
            ? (null, null, ClientsErrors.CompanyNotFound)
            : (company, document, document is null ? ClientsErrors.DocumentNotFound : null);
    }

    private async Task<(Company? Company, KycDocument? Document, Error? Error)> FindForOpeningAsync(
        Guid companyId, Guid documentId, CancellationToken cancellationToken)
    {
        var found = await FindAsync(companyId, documentId, cancellationToken);
        return found.Error is null && !await access.CanOpenKycAsync(found.Company!.OwnerId, cancellationToken)
            ? (null, null, ClientsErrors.UnmaskNotAllowed)
            : found;
    }

    private async Task<KycDocumentResponse> ToResponseAsync(KycDocument document, CancellationToken cancellationToken)
    {
        var names = document.VerifiedBy is { } by
            ? await users.GetNamesAsync([by], cancellationToken)
            : new Dictionary<Guid, string>();
        return ToResponse(document, names, access.Today);
    }
}
