using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Crm.Clients.Application.Abstractions;
using Crm.Clients.Application.Billing;
using Crm.Clients.Application.Companies;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Billing;
using Crm.Clients.Domain.Commercial;
using Crm.Clients.Domain.Enrollments;
using Crm.Clients.Domain.Leads;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Directory;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;
using Crm.SharedKernel.Security;

namespace Crm.Clients.Application.Commercial;

/// <summary>What arrives when a client accepts a quotation, or when their signed copy is recorded.</summary>
public sealed record AcceptanceUpload(string? Method, string? SignatoryName, DateOnly? Date, int? AdvancePercent, KycUploadFile? File);

/// <summary>
/// Offer agreements: made from the template when a client accepts a quotation, signed through a
/// link or by uploading the signed copy, and locked once signed (SRS FR-QT-04 and 05).
/// </summary>
public sealed class AgreementService(
    IAgreementRepository agreements,
    IQuotationRepository quotations,
    IEnrollmentRepository enrollments,
    ICompanyRepository companies,
    ICommercialRepository commercial,
    QuotationService quotationService,
    ProformaIssuer proformas,
    IBillingRepository billing,
    IClientsUnitOfWork unitOfWork,
    ClientAccess access,
    IUserLookup users,
    IFileStore files,
    IAuditTrail audit)
{
    private const string EntityType = "Agreement";
    private const string Series = "AGR";
    private const string TemplateVersion = "1";
    private static readonly string[] AllowedExtensions = [".pdf", ".jpg", ".jpeg", ".png"];
    private static readonly JsonSerializerOptions TermsJson = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<AgreementListItem>> ListAsync(CancellationToken cancellationToken)
    {
        var scope = await access.ScopeAsync(Permissions.Quotation.Read, cancellationToken);
        if (scope is null)
        {
            return [];
        }

        var items = await agreements.ListAsync(cancellationToken);
        var quotes = (await quotations.FindManyAsync([.. items.Select(a => a.QuotationId).Distinct()], cancellationToken))
            .Where(q => scope == PermissionScope.All || q.OwnerId == access.UserId)
            .ToDictionary(q => q.Id);
        var companyNames = await companies.GetTradeNamesAsync([.. items.Select(a => a.CompanyId).Distinct()], cancellationToken);
        return
        [
            .. items.Where(a => quotes.ContainsKey(a.QuotationId))
                .Select(a => ToListItem(a, ReadTerms(a), quotes[a.QuotationId], companyNames.GetValueOrDefault(a.CompanyId, string.Empty))),
        ];
    }

    public async Task<Result<AgreementResponse>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var (agreement, quotation) = await FindAsync(id, Permissions.Quotation.Read, cancellationToken);
        return agreement is null || quotation is null
            ? ClientsErrors.AgreementNotFound
            : await ToResponseAsync(agreement, quotation, null, cancellationToken);
    }

    /// <summary>
    /// The client accepted the quotation. With an e-signature the agreement waits for the client
    /// to sign through a link; with a signed copy it is signed at once and the quotation is accepted.
    /// </summary>
    public async Task<Result<AgreementResponse>> CreateAsync(Guid quotationId, AcceptanceUpload upload, CancellationToken cancellationToken)
    {
        var quotation = await quotations.FindAsync(quotationId, cancellationToken);
        if (quotation is null)
        {
            return ClientsErrors.QuotationNotFound;
        }

        if (!await CanAsync(Permissions.Quotation.Update, quotation, cancellationToken))
        {
            return ClientsErrors.QuotationNotYours;
        }

        if (!quotation.IsOpen)
        {
            return ClientsErrors.QuotationNotOpen;
        }

        if (quotation.IsExpired(access.Today))
        {
            return ClientsErrors.QuotationExpired;
        }

        if (quotation.DiscountApproval == DiscountApproval.Needed)
        {
            return ClientsErrors.QuotationNeedsApproval;
        }

        if (await agreements.FindCurrentAsync(quotation.Id, cancellationToken) is { } existing)
        {
            return ClientsErrors.AgreementExists(existing.Number);
        }

        if (Validate(upload, fileRequired: upload.Method == nameof(SigningMethod.SignedCopy), full: true) is { } invalid)
        {
            return invalid;
        }

        var method = Enum.Parse<SigningMethod>(upload.Method!);
        var terms = await BuildTermsAsync(quotation, cancellationToken);
        var financialYear = FinancialYear.Of(access.Today);
        var number = Agreement.NumberFor(financialYear, await commercial.NextNumberAsync(Series, financialYear, cancellationToken));
        var agreement = Agreement.Create(
            number, quotation, method, upload.SignatoryName!, upload.Date!.Value, upload.AdvancePercent!.Value,
            JsonSerializer.Serialize(terms, TermsJson), access.UserId, access.Now);
        agreements.Add(agreement);

        string? token = null;
        Proforma? proforma = null;
        if (method == SigningMethod.ESignature)
        {
            token = NewToken();
            agreement.IssueLink(Hash(token), access.Now);
        }
        else
        {
            var saved = await files.SaveAsync(upload.File!.Content, upload.File.FileName, upload.File.ContentType, cancellationToken);
            agreement.RecordSignedCopy(new SignedCopy(saved.Id, saved.FileName), upload.Date.Value, access.UserId, access.Now);
            quotation.Accept(upload.Date.Value, access.Now);
            proforma = await proformas.IssueAsync(agreement, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync(
            "Create", agreement,
            method == SigningMethod.ESignature
                ? $"Agreement created from {quotation.Number}. It waits for the client to sign."
                : $"Agreement created from {quotation.Number} with the signed copy {agreement.SignedFileName}.",
            cancellationToken);
        if (proforma is not null)
        {
            await proformas.LogAsync(proforma, agreement, cancellationToken);
        }

        return await ToResponseAsync(agreement, quotation, token, cancellationToken);
    }

    /// <summary>A new signing link for the client. Any earlier link stops working.</summary>
    public async Task<Result<AgreementResponse>> IssueLinkAsync(Guid id, CancellationToken cancellationToken)
    {
        var (agreement, quotation) = await FindAsync(id, Permissions.Quotation.Update, cancellationToken);
        if (agreement is null || quotation is null)
        {
            return ClientsErrors.AgreementNotFound;
        }

        var token = NewToken();
        if (!agreement.IssueLink(Hash(token), access.Now))
        {
            return ClientsErrors.AgreementNotAwaiting;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync("Update", agreement, "A new signing link was made for the client.", cancellationToken);
        return await ToResponseAsync(agreement, quotation, token, cancellationToken);
    }

    /// <summary>The client signed on paper after all: the signed copy is uploaded and the agreement is locked.</summary>
    public async Task<Result<AgreementResponse>> RecordSignatureAsync(Guid id, AcceptanceUpload upload, CancellationToken cancellationToken)
    {
        var (agreement, quotation) = await FindAsync(id, Permissions.Quotation.Update, cancellationToken);
        if (agreement is null || quotation is null)
        {
            return ClientsErrors.AgreementNotFound;
        }

        if (agreement.Status != AgreementStatus.AwaitingClient)
        {
            return ClientsErrors.AgreementNotAwaiting;
        }

        if (Validate(upload, fileRequired: true, full: false) is { } invalid)
        {
            return invalid;
        }

        var saved = await files.SaveAsync(upload.File!.Content, upload.File.FileName, upload.File.ContentType, cancellationToken);
        agreement.RecordSignedCopy(new SignedCopy(saved.Id, saved.FileName), upload.Date!.Value, access.UserId, access.Now);
        if (!quotation.Accept(upload.Date.Value, access.Now))
        {
            await files.DeleteAsync(saved.Id, cancellationToken);
            return ClientsErrors.QuotationNotOpen;
        }

        var proforma = await proformas.IssueAsync(agreement, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync("Approve", agreement, $"Signature recorded with the signed copy {saved.FileName}. The agreement is locked.", cancellationToken);
        await proformas.LogAsync(proforma, agreement, cancellationToken);
        return await ToResponseAsync(agreement, quotation, null, cancellationToken);
    }

    public async Task<Result<StoredFileContent>> OpenSignedCopyAsync(Guid id, CancellationToken cancellationToken)
    {
        var (agreement, quotation) = await FindAsync(id, Permissions.Quotation.Read, cancellationToken);
        if (agreement is null || quotation is null)
        {
            return ClientsErrors.AgreementNotFound;
        }

        var content = agreement.SignedFileId is { } fileId ? await files.OpenAsync(fileId, cancellationToken) : null;
        if (content is null)
        {
            return ClientsErrors.FileMissing;
        }

        await WriteAsync("File view", agreement, $"Opened the signed copy {agreement.SignedFileName}.", cancellationToken);
        return content;
    }

    /// <summary>What the client sees on the signing link: the agreement, signed or not.</summary>
    public async Task<Result<ClientAgreementResponse>> GetForClientAsync(string token, CancellationToken cancellationToken)
    {
        var (agreement, error) = await FindByLinkAsync(token, cancellationToken);
        return agreement is null ? error! : ToClientResponse(agreement);
    }

    /// <summary>The client typed their name and confirmed their authority. The agreement is locked and the quotation accepted.</summary>
    public async Task<Result<ClientAgreementResponse>> SignByClientAsync(
        string token, ClientSignatureRequest request, ConsentOrigin origin, CancellationToken cancellationToken)
    {
        var (agreement, error) = await FindByLinkAsync(token, cancellationToken);
        if (agreement is null)
        {
            return error!;
        }

        var quotation = await quotations.FindAsync(agreement.QuotationId, cancellationToken)
            ?? throw new InvalidOperationException($"Agreement {agreement.Number} has no quotation.");
        if (!agreement.SignByClient(request.FullName, origin, access.Today, access.Now) || !quotation.Accept(access.Today, access.Now))
        {
            return ClientsErrors.AgreementNotAwaiting;
        }

        var proforma = await proformas.IssueAsync(agreement, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord(
                "Approve", EntityType, agreement.Number, agreement.Id,
                $"Signed electronically by {agreement.SignedByName} through the client link. The agreement is locked."),
            cancellationToken);
        await proformas.LogAsync(proforma, agreement, cancellationToken);
        return ToClientResponse(agreement);
    }

    /// <summary>The terms as they were copied when the agreement was made.</summary>
    internal static AgreementTerms ReadTerms(Agreement agreement) =>
        JsonSerializer.Deserialize<AgreementTerms>(agreement.Terms, TermsJson)
        ?? throw new InvalidOperationException($"Agreement {agreement.Number} has no terms.");

    private static string NewToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static ClientAgreementResponse ToClientResponse(Agreement agreement) => new(
        agreement.Number, agreement.Status.ToString(), ReadTerms(agreement), agreement.AgreementDate, agreement.SignedOn,
        agreement.SignedByName);

    private static AgreementListItem ToListItem(Agreement agreement, AgreementTerms terms, Quotation quotation, string companyName) => new(
        agreement.Id, agreement.Number, quotation.Id, quotation.Number, agreement.CompanyId, companyName,
        terms.Parties.Audit.FacilityName, terms.Parties.Audit.SchemeName, terms.Currency, terms.TotalAmount, agreement.SignedOn,
        agreement.Status.ToString());

    private Error? Validate(AcceptanceUpload upload, bool fileRequired, bool full)
    {
        Dictionary<string, string[]> errors = [];
        if (full)
        {
            if (!Rules.IsName<SigningMethod>(upload.Method))
            {
                errors["method"] = ["Choose how the client will sign."];
            }

            var name = upload.SignatoryName?.Trim() ?? string.Empty;
            if (name.Length is < 3 or > Agreement.NameMaxLength)
            {
                errors["signatoryName"] = ["Enter the full name of the person who signs."];
            }

            if (upload.AdvancePercent is not (>= 0 and <= 100))
            {
                errors["advancePercent"] = ["Enter a percentage from 0 to 100."];
            }
        }

        if (upload.Date is not { } date)
        {
            errors["date"] = ["Choose the date."];
        }
        else if (date > access.Today)
        {
            errors["date"] = ["The date cannot be in the future."];
        }

        if (upload.File is { } file)
        {
            if (file.Size is 0 or > KycService.MaxFileBytes)
            {
                errors["file"] = ["The file must be 10 MB or smaller, and not empty."];
            }
            else if (!AllowedExtensions.Contains(Path.GetExtension(file.FileName).ToLowerInvariant()))
            {
                errors["file"] = ["Upload a PDF, JPG or PNG file."];
            }
        }
        else if (fileRequired)
        {
            errors["file"] = ["Upload the signed agreement."];
        }

        return errors.Count == 0 ? null : Error.Validation("agreements.invalid", "Check the marked fields.", errors);
    }

    private async Task<AgreementTerms> BuildTermsAsync(Quotation quotation, CancellationToken cancellationToken)
    {
        var company = await companies.FindAsync(quotation.CompanyId, cancellationToken)
            ?? throw new InvalidOperationException($"Quotation {quotation.Number} has no company.");
        var owner = quotation.OwnerId is { } ownerId
            ? (await users.GetNamesAsync([ownerId], cancellationToken)).GetValueOrDefault(ownerId)
            : null;
        return new AgreementTerms(
            TemplateVersion,
            await quotationService.PartiesAsync(quotation, company, cancellationToken),
            quotation.Number,
            company.LegalName,
            owner ?? (await users.GetNamesAsync([access.UserId], cancellationToken)).GetValueOrDefault(access.UserId, string.Empty),
            quotation.ManDays,
            quotation.Currency,
            quotation.Net,
            quotation.Tax,
            quotation.Total,
            company.DataRegion == Domain.Companies.DataRegion.India ? "India" : "European Union",
            Lead.PrivacyNoticeVersion);
    }

    private async Task<bool> CanAsync(string permission, Quotation quotation, CancellationToken cancellationToken) =>
        await access.ScopeAsync(permission, cancellationToken) switch
        {
            PermissionScope.All => true,
            PermissionScope.Own => quotation.OwnerId == access.UserId,
            _ => false,
        };

    private async Task<(Agreement? Agreement, Quotation? Quotation)> FindAsync(Guid id, string permission, CancellationToken cancellationToken)
    {
        var agreement = await agreements.FindAsync(id, cancellationToken);
        var quotation = agreement is null ? null : await quotations.FindAsync(agreement.QuotationId, cancellationToken);
        return agreement is null || quotation is null || !await CanAsync(permission, quotation, cancellationToken)
            ? (null, null)
            : (agreement, quotation);
    }

    private async Task<(Agreement? Agreement, Error? Error)> FindByLinkAsync(string token, CancellationToken cancellationToken)
    {
        var agreement = string.IsNullOrWhiteSpace(token) || token.Length > 100
            ? null
            : await agreements.FindByLinkAsync(Hash(token), cancellationToken);
        return agreement?.LinkStateAt(access.Now) switch
        {
            null => (null, ClientsErrors.AgreementLinkNotFound),
            AgreementLinkState.Expired => (null, ClientsErrors.AgreementLinkExpired),
            AgreementLinkState.Closed => (null, ClientsErrors.AgreementWithdrawn),
            _ => (agreement, null),
        };
    }

    private Task WriteAsync(string action, Agreement agreement, string detail, CancellationToken cancellationToken) =>
        audit.WriteAsync(new AuditRecord(action, EntityType, agreement.Number, agreement.Id, detail), cancellationToken);

    private async Task<AgreementResponse> ToResponseAsync(
        Agreement agreement, Quotation quotation, string? token, CancellationToken cancellationToken)
    {
        var enrollment = (await enrollments.FindManyAsync([quotation.EnrollmentId], cancellationToken)).Single();
        var companyNames = await companies.GetTradeNamesAsync([agreement.CompanyId], cancellationToken);
        var terms = ReadTerms(agreement);
        var proforma = await billing.FindByAgreementAsync(agreement.Id, cancellationToken);
        var mayReadBilling = await access.ScopeAsync(Permissions.Billing.Read, cancellationToken) is not null;
        return new AgreementResponse(
            ToListItem(agreement, terms, quotation, companyNames.GetValueOrDefault(agreement.CompanyId, string.Empty)),
            terms,
            agreement.Method.ToString(),
            agreement.SignatoryName,
            agreement.AgreementDate,
            agreement.AdvancePercent,
            agreement.SignedByName,
            agreement.SignedFileName,
            enrollment.Id,
            enrollment.Number,
            agreement.LinkExpiresAt,
            agreement.Status == AgreementStatus.AwaitingClient && await CanAsync(Permissions.Quotation.Update, quotation, cancellationToken),
            token,
            proforma is null || !mayReadBilling
                ? null
                : new AgreementProformaLink(proforma.Id, proforma.Number, proforma.StatusOn(access.Today).ToString()),
            proforma is null && agreement.Status == AgreementStatus.Signed
                && await access.ScopeAsync(Permissions.Billing.Create, cancellationToken) is not null);
    }
}
