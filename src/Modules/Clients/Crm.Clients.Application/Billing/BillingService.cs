using Crm.Clients.Application.Abstractions;
using Crm.Clients.Application.Commercial;
using Crm.Clients.Application.Companies;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Billing;
using Crm.Clients.Domain.Commercial;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Directory;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;

namespace Crm.Clients.Application.Billing;

/// <summary>A payment as it arrives from the form, before it is checked.</summary>
public sealed record PaymentUpload(
    Guid? ProformaId, decimal? Amount, DateOnly? ReceivedOn, string? Mode, string? Reference, Guid? BankAccountId, KycUploadFile? File);

public sealed record CreditUpload(DateOnly? PayBy, string? Reason, KycUploadFile? File);

/// <summary>
/// Proforma invoices, the payments received against them and credit exceptions
/// (SRS FR-FIN-01 to 03). Finance records; Admin, Sales and Operations read.
/// </summary>
public sealed class BillingService(
    IBillingRepository billing,
    IAgreementRepository agreements,
    IQuotationRepository quotations,
    ICompanyRepository companies,
    ICommercialRepository commercial,
    RateCardService settings,
    ProformaIssuer issuer,
    IClientsUnitOfWork unitOfWork,
    ClientAccess access,
    IUserLookup users,
    IFileStore files,
    IAuditTrail audit)
{
    private const string ReceiptEntity = "Receipt";
    private const string ReceiptSeries = "RC";
    private static readonly string[] AllowedExtensions = [".pdf", ".jpg", ".jpeg", ".png"];

    public async Task<ProformaListResponse> ListAsync(CancellationToken cancellationToken)
    {
        var items = await billing.ListAsync(cancellationToken);
        var names = await NamesAsync(items, cancellationToken);
        var mayChange = await MayAsync(Permissions.Billing.Update, cancellationToken);
        return new ProformaListResponse(
            [.. items.Select(p => ToListItem(p, names))],
            [.. items.Where(p => p.Credit is not null).OrderByDescending(p => p.Credit!.ApprovedAt).Select(p => ToResponse(p.Credit!, p, names))],
            await MayAsync(Permissions.Billing.Create, cancellationToken),
            mayChange);
    }

    public async Task<Result<ProformaResponse>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var proforma = await billing.FindAsync(id, cancellationToken);
        return proforma is null ? ClientsErrors.ProformaNotFound : await ToResponseAsync(proforma, cancellationToken);
    }

    /// <summary>
    /// Raises the proforma for a signed agreement that has none. Signing does this by itself;
    /// this is for agreements signed before proformas existed.
    /// </summary>
    public async Task<Result<ProformaResponse>> CreateForAgreementAsync(Guid agreementId, CancellationToken cancellationToken)
    {
        var agreement = await agreements.FindAsync(agreementId, cancellationToken);
        if (agreement is null)
        {
            return ClientsErrors.AgreementNotFound;
        }

        if (agreement.Status != AgreementStatus.Signed)
        {
            return ClientsErrors.AgreementNotSigned;
        }

        if (await billing.FindByAgreementAsync(agreement.Id, cancellationToken) is { } existing)
        {
            return ClientsErrors.ProformaExists(existing.Number);
        }

        var proforma = await issuer.IssueAsync(agreement, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await issuer.LogAsync(proforma, agreement, cancellationToken);
        return await ToResponseAsync(proforma, cancellationToken);
    }

    public async Task<Result<ProformaResponse>> ChangeAdvanceAsync(Guid id, AdvanceRequest request, CancellationToken cancellationToken)
    {
        var proforma = await billing.FindAsync(id, cancellationToken);
        if (proforma is null)
        {
            return ClientsErrors.ProformaNotFound;
        }

        if (request.DueOn!.Value < proforma.IssuedOn)
        {
            return ClientsErrors.Field("proformas.invalid", "dueOn", "The due date cannot be before the proforma date.");
        }

        if (!proforma.ChangeAdvance(request.AdvancePercent, request.DueOn.Value, access.Now))
        {
            return ClientsErrors.AdvanceLocked;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord(
                "Update", ProformaIssuer.EntityType, proforma.Number, proforma.Id,
                $"Advance changed to {proforma.AdvancePercent}%, due {proforma.DueOn:dd MMM yyyy}."),
            cancellationToken);
        return await ToResponseAsync(proforma, cancellationToken);
    }

    public async Task<PaymentListResponse> ListPaymentsAsync(CancellationToken cancellationToken)
    {
        var items = await billing.ListAsync(cancellationToken);
        var names = await NamesAsync(items, cancellationToken);
        var profile = await settings.CurrentProfileAsync(cancellationToken);
        return new PaymentListResponse(
            [
                .. items.SelectMany(p => p.Payments.Select(x => ToResponse(x, p, names)))
                    .OrderByDescending(x => x.ReceivedOn).ThenByDescending(x => x.Number),
            ],
            new OrganisationBlock(profile.TradingName, profile.Address, profile.Gstin, profile.Pan, profile.Email, profile.Phone),
            await MayAsync(Permissions.Billing.Create, cancellationToken));
    }

    /// <summary>What the payment and credit exception forms offer.</summary>
    public async Task<PaymentOptionsResponse> OptionsAsync(CancellationToken cancellationToken)
    {
        var items = await billing.ListAsync(cancellationToken);
        var names = await NamesAsync(items, cancellationToken);
        return new PaymentOptionsResponse(
            [
                .. items.Where(p => p.Outstanding > 0).Select(p => new PayableProforma(
                    p.Id, p.Number, names.Companies.GetValueOrDefault(p.CompanyId, p.ClientLegalName), p.FacilityName, p.Currency,
                    p.AdvanceDue > 0 ? p.AdvanceDue : p.Outstanding, p.Outstanding, p.Clearance is null)),
            ],
            [.. (await billing.ListBankAccountsAsync(cancellationToken)).Select(BankAccountService.ToResponse)],
            Enum.GetNames<PaymentMode>(),
            access.Today);
    }

    public async Task<Result<PaymentResponse>> RecordPaymentAsync(PaymentUpload upload, CancellationToken cancellationToken)
    {
        var proforma = upload.ProformaId is { } proformaId ? await billing.FindAsync(proformaId, cancellationToken) : null;
        var account = upload.BankAccountId is { } accountId ? await billing.FindBankAccountAsync(accountId, cancellationToken) : null;
        var reference = upload.Reference?.Trim() ?? string.Empty;

        Dictionary<string, string[]> errors = [];
        if (proforma is null)
        {
            errors["proformaId"] = ["Choose the proforma this payment is for."];
        }

        if (upload.Amount is not { } amount || amount <= 0 || decimal.Round(amount, 2) != amount)
        {
            errors["amount"] = ["Enter the amount received."];
        }
        else if (proforma is not null && amount > proforma.Outstanding)
        {
            errors["amount"] = [$"This is more than the {Money(proforma.Outstanding, proforma.Currency)} still due."];
        }

        if (upload.ReceivedOn is not { } receivedOn)
        {
            errors["receivedOn"] = ["Choose the date the money was received."];
        }
        else if (receivedOn > access.Today)
        {
            errors["receivedOn"] = ["The date cannot be in the future."];
        }

        if (!Rules.IsName<PaymentMode>(upload.Mode))
        {
            errors["mode"] = ["Choose how the money was paid."];
        }

        if (reference.Length is < 4 or > Payment.ReferenceMaxLength)
        {
            errors["reference"] = ["Enter the UTR or reference, 4 to 60 characters."];
        }
        else if (await billing.FindReceiptByReferenceAsync(reference, cancellationToken) is { } taken)
        {
            errors["reference"] = [$"This reference is already recorded on {taken}."];
        }

        if (account is null)
        {
            errors["bankAccountId"] = ["Choose the bank account the money arrived in."];
        }
        else if (proforma is not null && account.Currency != proforma.Currency)
        {
            errors["bankAccountId"] = [$"Choose an account in {proforma.Currency}."];
        }

        CheckFile(upload.File, errors);
        if (errors.Count > 0)
        {
            return Error.Validation("payments.invalid", "Check the marked fields.", errors);
        }

        var wasCleared = proforma!.Clearance is not null;
        var saved = upload.File is { } file ? await files.SaveAsync(file.Content, file.FileName, file.ContentType, cancellationToken) : null;
        var financialYear = FinancialYear.Of(upload.ReceivedOn!.Value);
        var number = Payment.NumberFor(financialYear, await commercial.NextNumberAsync(ReceiptSeries, financialYear, cancellationToken));
        var payment = proforma.Receive(
            number,
            new PaymentDetails(
                upload.Amount!.Value, upload.ReceivedOn.Value, Enum.Parse<PaymentMode>(upload.Mode!), reference, account!.BankName,
                saved is null ? null : new StoredDocument(saved.Id, saved.FileName)),
            access.UserId, access.Now)
            ?? throw new InvalidOperationException($"{proforma.Number} refused a payment that had passed the checks.");

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord(
                "Create", ReceiptEntity, payment.Number, payment.Id,
                $"Payment recorded: {Money(payment.Amount, payment.Currency)} against {proforma.Number}."
                + (!wasCleared && proforma.AdvanceReceived ? " The advance is received, so the audit can be scheduled." : string.Empty)),
            cancellationToken);
        return ToResponse(payment, proforma, await NamesAsync([proforma], cancellationToken));
    }

    public async Task<Result<ProformaResponse>> ApproveCreditAsync(Guid id, CreditUpload upload, CancellationToken cancellationToken)
    {
        var proforma = await billing.FindAsync(id, cancellationToken);
        if (proforma is null)
        {
            return ClientsErrors.ProformaNotFound;
        }

        if (proforma.Clearance is not null)
        {
            return ClientsErrors.CreditNotAllowed;
        }

        var reason = upload.Reason?.Trim() ?? string.Empty;
        Dictionary<string, string[]> errors = [];
        if (upload.PayBy is not { } payBy)
        {
            errors["payBy"] = ["Choose the date the client will pay by."];
        }
        else if (payBy < access.Today)
        {
            errors["payBy"] = ["The date cannot be in the past."];
        }

        if (reason.Length is < Rules.ReasonMinLength or > CreditException.ReasonMaxLength)
        {
            errors["reason"] = ["Enter a reason of at least 4 characters."];
        }

        CheckFile(upload.File, errors);
        if (errors.Count > 0)
        {
            return Error.Validation("proformas.invalid", "Check the marked fields.", errors);
        }

        var saved = upload.File is { } file ? await files.SaveAsync(file.Content, file.FileName, file.ContentType, cancellationToken) : null;
        proforma.ApproveCredit(
            reason, upload.PayBy!.Value, saved is null ? null : new StoredDocument(saved.Id, saved.FileName), access.UserId, access.Today,
            access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord(
                "Approve", ProformaIssuer.EntityType, proforma.Number, proforma.Id,
                $"Credit exception approved for {Money(proforma.Credit!.Amount, proforma.Currency)}, to be paid by {proforma.Credit.PayBy:dd MMM yyyy}. The audit can be scheduled.",
                reason),
            cancellationToken);
        return await ToResponseAsync(proforma, cancellationToken);
    }

    public async Task<Result<StoredFileContent>> OpenAdviceAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        var proforma = await billing.FindByPaymentAsync(paymentId, cancellationToken);
        var payment = proforma?.Payments.SingleOrDefault(p => p.Id == paymentId);
        if (payment is null)
        {
            return ClientsErrors.PaymentNotFound;
        }

        var content = payment.AdviceFileId is { } fileId ? await files.OpenAsync(fileId, cancellationToken) : null;
        if (content is null)
        {
            return ClientsErrors.FileMissing;
        }

        await audit.WriteAsync(
            new AuditRecord("File view", ReceiptEntity, payment.Number, payment.Id, $"Opened the bank advice {payment.AdviceFileName}."),
            cancellationToken);
        return content;
    }

    public async Task<Result<StoredFileContent>> OpenCreditFileAsync(Guid proformaId, CancellationToken cancellationToken)
    {
        var proforma = await billing.FindAsync(proformaId, cancellationToken);
        if (proforma is null)
        {
            return ClientsErrors.ProformaNotFound;
        }

        var content = proforma.Credit?.FileId is { } fileId ? await files.OpenAsync(fileId, cancellationToken) : null;
        if (content is null)
        {
            return ClientsErrors.FileMissing;
        }

        await audit.WriteAsync(
            new AuditRecord(
                "File view", ProformaIssuer.EntityType, proforma.Number, proforma.Id,
                $"Opened the credit exception document {proforma.Credit!.FileName}."),
            cancellationToken);
        return content;
    }

    internal static string Money(decimal amount, string currency) =>
        (currency == Currencies.Dollar ? "$" : "₹") + amount.ToString("#,##0.##", System.Globalization.CultureInfo.InvariantCulture);

    private static void CheckFile(KycUploadFile? file, Dictionary<string, string[]> errors)
    {
        if (file is null)
        {
            return;
        }

        if (file.Size is 0 or > KycService.MaxFileBytes)
        {
            errors["file"] = ["The file must be 10 MB or smaller, and not empty."];
        }
        else if (!AllowedExtensions.Contains(Path.GetExtension(file.FileName).ToLowerInvariant()))
        {
            errors["file"] = ["Upload a PDF, JPG or PNG file."];
        }
    }

    internal async Task<bool> MayAsync(string permission, CancellationToken cancellationToken) =>
        await access.ScopeAsync(permission, cancellationToken) is not null;

    internal async Task<BillingNames> NamesAsync(IReadOnlyCollection<Proforma> items, CancellationToken cancellationToken) => new(
        await companies.GetTradeNamesAsync([.. items.Select(p => p.CompanyId).Distinct()], cancellationToken),
        await users.GetNamesAsync(
            [
                .. items.SelectMany(p => p.Payments.Select(x => x.RecordedBy))
                    .Concat(items.Where(p => p.Credit is not null).Select(p => p.Credit!.ApprovedBy))
                    .Concat(items.Where(p => p.Invoice is not null).SelectMany(p => p.Invoice!.CreditNotes.Select(c => c.CreatedBy)))
                    .Distinct(),
            ],
            cancellationToken),
        access.Today);

    private static ProformaListItem ToListItem(Proforma proforma, BillingNames names) => new(
        proforma.Id, proforma.Number, proforma.CompanyId, names.Companies.GetValueOrDefault(proforma.CompanyId, proforma.ClientLegalName),
        proforma.FacilityName, proforma.SchemeName, proforma.IssuedOn, proforma.DueOn, proforma.AdvancePercent, proforma.Currency,
        proforma.Amount, proforma.Received, proforma.StatusOn(names.Today).ToString(), proforma.Credit is not null,
        proforma.Invoice?.Id, proforma.Invoice?.Number, proforma.Invoice is null && proforma.Clearance is not null);

    internal static PaymentResponse ToResponse(Payment payment, Proforma proforma, BillingNames names) => new(
        payment.Id, payment.Number, proforma.Id, proforma.Number, proforma.CompanyId,
        names.Companies.GetValueOrDefault(proforma.CompanyId, proforma.ClientLegalName), proforma.ClientLegalName, proforma.FacilityName,
        payment.ReceivedOn, payment.Mode.ToString(), payment.Reference, payment.BankAccount, payment.Currency, payment.Amount,
        payment.AdviceFileName, names.Users.GetValueOrDefault(payment.RecordedBy));

    private static CreditExceptionResponse ToResponse(CreditException credit, Proforma proforma, BillingNames names) => new(
        credit.Id, proforma.Id, proforma.Number, names.Companies.GetValueOrDefault(proforma.CompanyId, proforma.ClientLegalName),
        proforma.FacilityName, proforma.Currency, credit.Amount, credit.Reason, credit.PayBy, credit.FileName,
        names.Users.GetValueOrDefault(credit.ApprovedBy), credit.ApprovedOn, proforma.AdvanceReceived ? "Paid" : "Approved");

    private async Task<ProformaResponse> ToResponseAsync(Proforma proforma, CancellationToken cancellationToken)
    {
        var agreement = await agreements.FindAsync(proforma.AgreementId, cancellationToken)
            ?? throw new InvalidOperationException($"Proforma {proforma.Number} has no agreement.");
        var quotation = (await quotations.FindManyAsync([proforma.QuotationId], cancellationToken)).Single();
        var names = await NamesAsync([proforma], cancellationToken);
        var accounts = await billing.ListBankAccountsAsync(cancellationToken);
        var mayChange = await MayAsync(Permissions.Billing.Update, cancellationToken);
        return new ProformaResponse(
            ToListItem(proforma, names),
            proforma.ClientLegalName,
            AgreementService.ReadTerms(agreement).Parties,
            QuotationService.LinesOf(quotation),
            QuotationService.AmountsOf(quotation),
            quotation.DiscountPercent,
            accounts.FirstOrDefault(a => a.Currency == proforma.Currency) is { } account ? BankAccountService.ToResponse(account) : null,
            proforma.AdvanceDue,
            proforma.Outstanding,
            proforma.Clearance?.ToString(),
            [.. proforma.Payments.OrderByDescending(p => p.ReceivedOn).ThenByDescending(p => p.Number).Select(p => ToResponse(p, proforma, names))],
            proforma.Credit is null ? null : ToResponse(proforma.Credit, proforma, names),
            new ProformaLinks(quotation.Id, quotation.Number, agreement.Id, agreement.Number),
            new ProformaRights(
                EditAdvance: mayChange && proforma.Payments.Count == 0 && proforma.Credit is null,
                RecordPayment: proforma.Outstanding > 0 && await MayAsync(Permissions.Billing.Create, cancellationToken),
                ApproveCredit: mayChange && proforma.Clearance is null,
                CreateInvoice: proforma.Invoice is null && proforma.Clearance is not null
                    && await MayAsync(Permissions.Billing.Create, cancellationToken)));
    }

    internal sealed record BillingNames(
        IReadOnlyDictionary<Guid, string> Companies, IReadOnlyDictionary<Guid, string> Users, DateOnly Today);
}
