using Crm.Clients.Application.Abstractions;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Commercial;
using Crm.Clients.Domain.Companies;
using Crm.Clients.Domain.Enrollments;
using Crm.Clients.Domain.Facilities;
using Crm.Clients.Domain.Research;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Directory;
using Crm.Portals.Contracts;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;
using Crm.SharedKernel.Security;

namespace Crm.Clients.Application.Commercial;

/// <summary>
/// Quotations: priced from the rate card once research says Go, discounted with a reason,
/// revised with a history, and approved by an Admin when the discount is above the limit
/// (SRS FR-QT-01 to 03 and 06).
/// </summary>
public sealed class QuotationService(
    IQuotationRepository quotations,
    IAgreementRepository agreements,
    IEnrollmentRepository enrollments,
    IResearchRepository research,
    ICompanyRepository companies,
    IFacilityRepository facilities,
    ICommercialRepository commercial,
    RateCardService settings,
    IClientsUnitOfWork unitOfWork,
    ClientAccess access,
    IUserLookup users,
    ISchemeDirectory schemes,
    IAuditTrail audit)
{
    public const string EntityType = "Quotation";
    private const string Series = "QT";
    private const int DefaultValidDays = 30;

    /// <summary>The stored status, or Expired once a quotation with the client is past its last day.</summary>
    internal static string StatusOf(Quotation quotation, DateOnly today) =>
        quotation.IsExpired(today) ? "Expired" : quotation.Status.ToString();

    public async Task<IReadOnlyList<QuotationListItem>> ListAsync(CancellationToken cancellationToken)
    {
        var scope = await access.ScopeAsync(Permissions.Quotation.Read, cancellationToken);
        if (scope is null)
        {
            return [];
        }

        var items = await quotations.ListAsync(scope == PermissionScope.Own ? access.UserId : null, cancellationToken);
        var names = await NamesAsync(items, cancellationToken);
        return [.. items.Select(q => ToListItem(q, names))];
    }

    public async Task<Result<QuotationResponse>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var quotation = await quotations.FindAsync(id, cancellationToken);
        if (quotation is null || !await CanAsync(Permissions.Quotation.Read, quotation, cancellationToken))
        {
            return ClientsErrors.QuotationNotFound;
        }

        return await ToResponseAsync(quotation, cancellationToken);
    }

    /// <summary>The approved enrollments that have no quotation yet, each with the fees its rate card gives.</summary>
    public async Task<QuotationOptionsResponse> OptionsAsync(CancellationToken cancellationToken)
    {
        var profile = await settings.CurrentProfileAsync(cancellationToken);
        var approved = await enrollments.ListApprovedAsync(cancellationToken);
        var taken = await quotations.LiveByEnrollmentAsync([.. approved.Select(e => e.Id)], cancellationToken);
        var decisions = (await research.ListAsync(cancellationToken)).ToDictionary(f => f.EnrollmentId);
        var cards = await commercial.ListRateCardsAsync(cancellationToken);
        var schemeNames = await SchemeNamesAsync(cancellationToken);
        List<QuotableEnrollment> open = [];
        foreach (var enrollment in approved.Where(e => !taken.ContainsKey(e.Id)))
        {
            var company = await companies.FindAsync(enrollment.CompanyId, cancellationToken);
            var facility = await facilities.FindAsync(enrollment.FacilityId, cancellationToken);
            if (company is null || facility is null)
            {
                continue;
            }

            var currency = Currencies.For(company.Country);
            var card = CardFor(cards, enrollment.SchemeCode, company.Country, access.Today);
            var treatment = Quotation.TreatmentFor(currency, company.State, profile.State);
            open.Add(new QuotableEnrollment(
                enrollment.Id, enrollment.Number, company.TradeName, facility.Name,
                schemeNames.GetValueOrDefault(enrollment.SchemeCode, enrollment.SchemeCode), currency,
                decisions.GetValueOrDefault(enrollment.Id)?.Conditions,
                card is not null,
                [.. (card?.FeesFor(facility.Workers) ?? []).Select(f => new FeeLineRequest(f.Item, f.Quantity, f.Rate))],
                new QuotationTax(treatment.ToString(), treatment == TaxTreatment.Export ? 0m : profile.GstRatePercent)));
        }

        return new QuotationOptionsResponse(
            open, profile.DiscountLimitPercent, Quotation.MaxDiscountPercent, access.Today, DefaultValidDays);
    }

    public async Task<Result<QuotationResponse>> CreateAsync(QuotationRequest request, CancellationToken cancellationToken)
    {
        var enrollment = await enrollments.FindAsync(request.EnrollmentId, cancellationToken);
        if (enrollment is null)
        {
            return ClientsErrors.Field("quotations.enrollment_unknown", nameof(request.EnrollmentId), "Choose an approved enrollment.");
        }

        var decision = await research.FindByEnrollmentAsync(enrollment.Id, cancellationToken);
        if (enrollment.Status != EnrollmentStatus.Approved
            || decision is not { Status: ResearchStatus.Decided, Decision: ResearchDecision.Go or ResearchDecision.GoWithConditions })
        {
            return ClientsErrors.QuotationEnrollmentNotApproved;
        }

        if ((await enrollments.ListConsentsAsync(enrollment.CompanyId, cancellationToken))
            .Any(c => c.EnrollmentId == enrollment.Id && c.Purpose == Domain.Enrollments.ConsentPurpose.AuditServices && c.WithdrawnAt is not null))
        {
            return ClientsErrors.NoConsentForAudit;
        }

        if ((await quotations.LiveByEnrollmentAsync([enrollment.Id], cancellationToken)).GetValueOrDefault(enrollment.Id) is { } existing)
        {
            return ClientsErrors.QuotationExists(existing.Number);
        }

        var company = await companies.FindAsync(enrollment.CompanyId, cancellationToken)
            ?? throw new InvalidOperationException($"Enrollment {enrollment.Number} has no company.");
        var profile = await settings.CurrentProfileAsync(cancellationToken);
        var currency = Currencies.For(company.Country);
        var subject = new QuotationSubject(
            enrollment.Id, enrollment.CompanyId, enrollment.FacilityId, enrollment.SchemeCode, currency,
            Quotation.TreatmentFor(currency, company.State, profile.State), profile.GstRatePercent,
            company.OwnerId ?? enrollment.OwnerId);
        var sequence = await commercial.NextNumberAsync(Series, FinancialYear.Of(access.Today), cancellationToken);
        var quotation = Quotation.Create(
            Quotation.NumberFor(FinancialYear.Of(access.Today), sequence), subject, ToTerms(request), profile.DiscountLimitPercent,
            access.UserId, access.Now);
        quotations.Add(quotation);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync("Create", quotation, $"Quotation created for {enrollment.Number}.", null, cancellationToken);
        return await ToResponseAsync(quotation, cancellationToken);
    }

    /// <summary>Changes a draft in place.</summary>
    public async Task<Result<QuotationResponse>> UpdateAsync(Guid id, QuotationRequest request, CancellationToken cancellationToken)
    {
        var (quotation, error) = await FindForChangeAsync(id, cancellationToken);
        if (quotation is null)
        {
            return error!;
        }

        var profile = await settings.CurrentProfileAsync(cancellationToken);
        if (!quotation.Edit(ToTerms(request), profile.DiscountLimitPercent, access.Now))
        {
            return ClientsErrors.QuotationNotDraft;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync("Update", quotation, "Quotation changed.", null, cancellationToken);
        return await ToResponseAsync(quotation, cancellationToken);
    }

    /// <summary>
    /// Makes the next revision of a quotation the client has seen. An agreement that was still
    /// waiting for the client is withdrawn, because it quoted the earlier fee.
    /// </summary>
    public async Task<Result<QuotationResponse>> ReviseAsync(Guid id, QuotationRequest request, CancellationToken cancellationToken)
    {
        var (quotation, error) = await FindForChangeAsync(id, cancellationToken);
        if (quotation is null)
        {
            return error!;
        }

        if (string.IsNullOrWhiteSpace(request.Note))
        {
            return ClientsErrors.Field("quotations.revision_note_required", nameof(request.Note), "Say what changed in this revision.");
        }

        var profile = await settings.CurrentProfileAsync(cancellationToken);
        if (!quotation.Revise(ToTerms(request), profile.DiscountLimitPercent, access.UserId, access.Now))
        {
            return ClientsErrors.QuotationNotOpen;
        }

        var withdrawn = await WithdrawAgreementAsync(quotation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync(
            "Update", quotation,
            $"Revision {quotation.Revision} created.{(withdrawn is null ? string.Empty : $" {withdrawn} was withdrawn.")}",
            request.Note.Trim(), cancellationToken);
        return await ToResponseAsync(quotation, cancellationToken);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var quotation = await quotations.FindAsync(id, cancellationToken);
        if (quotation is null)
        {
            return ClientsErrors.QuotationNotFound;
        }

        if (!await CanAsync(Permissions.Quotation.Update, quotation, cancellationToken))
        {
            return ClientsErrors.QuotationNotYours;
        }

        if (quotation.Status != QuotationStatus.Draft)
        {
            return ClientsErrors.QuotationDeleteNotDraft;
        }

        quotations.Remove(quotation);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync("Delete", quotation, "Draft quotation deleted.", null, cancellationToken);
        return Result.Success();
    }

    /// <summary>Records that the draft went to the chosen contacts. No message leaves the system yet.</summary>
    public async Task<Result<QuotationResponse>> SendAsync(Guid id, SendQuotationRequest request, CancellationToken cancellationToken)
    {
        var (quotation, error) = await FindForChangeAsync(id, cancellationToken);
        if (quotation is null)
        {
            return error!;
        }

        if (quotation.Status != QuotationStatus.Draft)
        {
            return ClientsErrors.QuotationNotDraft;
        }

        if (quotation.DiscountApproval == DiscountApproval.Needed)
        {
            return ClientsErrors.QuotationNeedsApproval;
        }

        var company = await companies.FindAsync(quotation.CompanyId, cancellationToken)
            ?? throw new InvalidOperationException($"Quotation {quotation.Number} has no company.");
        var chosen = company.Contacts.Where(c => request.ContactIds.Contains(c.Id)).ToList();
        if (chosen.Count == 0 || chosen.Count != request.ContactIds.Distinct().Count())
        {
            return ClientsErrors.Field("quotations.contact_unknown", nameof(request.ContactIds), "Choose at least one contact of this client.");
        }

        if (request.Channel == "Email" && chosen.Find(c => string.IsNullOrWhiteSpace(c.Email)) is { } noEmail)
        {
            return ClientsErrors.Field(
                "quotations.contact_no_email", nameof(request.ContactIds), $"{noEmail.FullName} has no email address. Add one or choose WhatsApp.");
        }

        var sentTo = string.Join(", ", chosen.Select(c => c.FullName));
        quotation.Send(request.Channel, sentTo.Length > Quotation.SentToMaxLength ? sentTo[..Quotation.SentToMaxLength] : sentTo, request.Message, access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync("Update", quotation, $"Marked as sent by {request.Channel} to {sentTo}.", null, cancellationToken);
        return await ToResponseAsync(quotation, cancellationToken);
    }

    public async Task<Result<QuotationResponse>> ApproveDiscountAsync(Guid id, CancellationToken cancellationToken)
    {
        var quotation = await quotations.FindAsync(id, cancellationToken);
        if (quotation is null)
        {
            return ClientsErrors.QuotationNotFound;
        }

        if (!quotation.ApproveDiscount(access.UserId, access.Now))
        {
            return ClientsErrors.QuotationNoApprovalNeeded;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync(
            "Approve", quotation, $"Discount of {quotation.DiscountPercent:0.##}% approved.", quotation.DiscountReason, cancellationToken);
        return await ToResponseAsync(quotation, cancellationToken);
    }

    /// <summary>The client said no. An agreement still waiting for them is withdrawn.</summary>
    public async Task<Result<QuotationResponse>> RejectAsync(Guid id, ReasonRequest request, CancellationToken cancellationToken)
    {
        var (quotation, error) = await FindForChangeAsync(id, cancellationToken);
        if (quotation is null)
        {
            return error!;
        }

        if (!quotation.Reject(request.Reason, access.Now))
        {
            return ClientsErrors.QuotationNotOpen;
        }

        await WithdrawAgreementAsync(quotation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync("Update", quotation, "Marked as rejected by the client.", quotation.RejectedReason, cancellationToken);
        return await ToResponseAsync(quotation, cancellationToken);
    }

    /// <summary>Who and what the quotation is printed for, as things stand now.</summary>
    internal async Task<DocumentParties> PartiesAsync(Quotation quotation, Company company, CancellationToken cancellationToken)
    {
        var enrollment = (await enrollments.FindManyAsync([quotation.EnrollmentId], cancellationToken)).Single();
        var facility = await facilities.FindAsync(quotation.FacilityId, cancellationToken)
            ?? throw new InvalidOperationException($"Quotation {quotation.Number} has no facility.");
        var payer = enrollment.PayingCompanyId == company.Id
            ? company
            : await companies.FindAsync(enrollment.PayingCompanyId, cancellationToken) ?? company;
        var scheme = (await schemes.ListAsync(cancellationToken))
            .FirstOrDefault(s => string.Equals(s.Code, quotation.SchemeCode, StringComparison.OrdinalIgnoreCase));
        var profile = await settings.CurrentProfileAsync(cancellationToken);
        return new DocumentParties(
            new OrganisationBlock(profile.TradingName, profile.Address, profile.Gstin, profile.Pan, profile.Email, profile.Phone),
            new BillToBlock(
                payer.LegalName,
                payer.Id == company.Id ? AddressOf(facility) : null,
                string.IsNullOrWhiteSpace(payer.State) ? payer.Country : $"{payer.State}, {payer.Country}",
                string.Equals(payer.Country, Currencies.HomeCountry, StringComparison.OrdinalIgnoreCase) ? "GSTIN" : "Tax ID",
                payer.TaxId),
            new AuditBlock(
                scheme?.Name ?? quotation.SchemeCode,
                scheme?.PortalName ?? quotation.SchemeCode,
                facility.Name,
                string.IsNullOrWhiteSpace(facility.City) ? company.TradeName : $"{company.TradeName}, {facility.City}",
                quotation.TaxTreatment == TaxTreatment.Export ? "Export of services" : $"Place of supply: {company.State}"),
            profile.SacCode);
    }

    private static string? AddressOf(Facility facility)
    {
        var address = string.Join(" ", new[] { facility.Address, facility.PostalCode }.Where(part => !string.IsNullOrWhiteSpace(part)));
        return address.Length == 0 ? null : address;
    }

    private static RateCard? CardFor(IReadOnlyList<RateCard> cards, string schemeCode, string country, DateOnly today) =>
        cards.Where(c => string.Equals(c.SchemeCode, schemeCode, StringComparison.OrdinalIgnoreCase)
                && c.Region == RateCard.RegionOf(country) && c.IsValidOn(today))
            .OrderByDescending(c => c.ValidFrom)
            .FirstOrDefault();

    private static QuotationTerms ToTerms(QuotationRequest request) => new(
        request.QuotedOn!.Value, request.ValidUntil!.Value,
        [.. request.Lines.Select(l => new FeeLine(l.Item, l.Quantity, l.Rate))],
        request.DiscountPercent, request.DiscountReason, request.Note);

    internal static IReadOnlyList<QuotationLineResponse> LinesOf(Quotation quotation) =>
        [.. quotation.Lines.OrderBy(l => l.Position).Select(l => new QuotationLineResponse(l.Item, l.Quantity, l.Rate, l.Amount))];

    internal static QuotationAmounts AmountsOf(Quotation quotation) => new(
        quotation.Subtotal, quotation.Subtotal - quotation.Net, quotation.Net,
        new QuotationTax(quotation.TaxTreatment.ToString(), quotation.TaxRatePercent), quotation.Tax, quotation.Total);

    private async Task<bool> CanAsync(string permission, Quotation quotation, CancellationToken cancellationToken) =>
        await access.ScopeAsync(permission, cancellationToken) switch
        {
            PermissionScope.All => true,
            PermissionScope.Own => quotation.OwnerId == access.UserId,
            _ => false,
        };

    private async Task<(Quotation? Quotation, Error? Error)> FindForChangeAsync(Guid id, CancellationToken cancellationToken)
    {
        var quotation = await quotations.FindAsync(id, cancellationToken);
        if (quotation is null)
        {
            return (null, ClientsErrors.QuotationNotFound);
        }

        return await CanAsync(Permissions.Quotation.Update, quotation, cancellationToken)
            ? (quotation, null)
            : (null, ClientsErrors.QuotationNotYours);
    }

    /// <returns>The number of the agreement that was withdrawn, if one was waiting for the client.</returns>
    private async Task<string?> WithdrawAgreementAsync(Quotation quotation, CancellationToken cancellationToken)
    {
        var agreement = await agreements.FindCurrentAsync(quotation.Id, cancellationToken);
        return agreement is not null && agreement.Withdraw(access.Now) ? agreement.Number : null;
    }

    private Task WriteAsync(string action, Quotation quotation, string detail, string? reason, CancellationToken cancellationToken) =>
        audit.WriteAsync(new AuditRecord(action, EntityType, quotation.Number, quotation.Id, detail, reason), cancellationToken);

    private async Task<IReadOnlyDictionary<string, string>> SchemeNamesAsync(CancellationToken cancellationToken) =>
        (await schemes.ListAsync(cancellationToken)).ToDictionary(s => s.Code, s => s.Name, StringComparer.OrdinalIgnoreCase);

    private async Task<QuotationNames> NamesAsync(IReadOnlyCollection<Quotation> items, CancellationToken cancellationToken) => new(
        await companies.GetTradeNamesAsync([.. items.Select(q => q.CompanyId).Distinct()], cancellationToken),
        await facilities.GetNamesAsync([.. items.Select(q => q.FacilityId).Distinct()], cancellationToken),
        await SchemeNamesAsync(cancellationToken),
        await users.GetNamesAsync(
            [.. items.Select(q => q.OwnerId).Where(id => id.HasValue).Select(id => id!.Value).Distinct()], cancellationToken),
        access.Today);

    private static QuotationListItem ToListItem(Quotation quotation, QuotationNames names) => new(
        quotation.Id, quotation.Number, quotation.Revision, quotation.EnrollmentId, quotation.CompanyId,
        names.Companies.GetValueOrDefault(quotation.CompanyId, string.Empty),
        names.Facilities.GetValueOrDefault(quotation.FacilityId, string.Empty),
        names.Schemes.GetValueOrDefault(quotation.SchemeCode, quotation.SchemeCode),
        quotation.Currency, quotation.QuotedOn, quotation.ValidUntil, quotation.DiscountPercent, quotation.Total,
        StatusOf(quotation, names.Today), quotation.OwnerId,
        quotation.OwnerId is { } owner ? names.Users.GetValueOrDefault(owner) : null,
        quotation.DiscountApproval == DiscountApproval.Needed);

    private async Task<QuotationResponse> ToResponseAsync(Quotation quotation, CancellationToken cancellationToken)
    {
        var company = await companies.FindAsync(quotation.CompanyId, cancellationToken)
            ?? throw new InvalidOperationException($"Quotation {quotation.Number} has no company.");
        var enrollment = (await enrollments.FindManyAsync([quotation.EnrollmentId], cancellationToken)).Single();
        var profile = await settings.CurrentProfileAsync(cancellationToken);
        var agreement = await agreements.FindCurrentAsync(quotation.Id, cancellationToken);
        var decision = await research.FindByEnrollmentAsync(quotation.EnrollmentId, cancellationToken);
        var makers = await users.GetNamesAsync([.. quotation.Revisions.Select(r => r.MadeBy).Distinct()], cancellationToken);
        var expired = quotation.IsExpired(access.Today);
        var mayChange = await CanAsync(Permissions.Quotation.Update, quotation, cancellationToken);
        var draft = quotation.Status == QuotationStatus.Draft;
        var needsApproval = quotation.DiscountApproval == DiscountApproval.Needed;
        return new QuotationResponse(
            ToListItem(quotation, await NamesAsync([quotation], cancellationToken)),
            enrollment.Number,
            company.LegalName,
            LinesOf(quotation),
            AmountsOf(quotation),
            quotation.DiscountReason,
            quotation.DiscountApproval.ToString(),
            profile.DiscountLimitPercent,
            quotation.Revisions.OrderBy(r => r.Revision).Last().Note,
            [
                .. quotation.Revisions.OrderByDescending(r => r.Revision).Select(r => new QuotationRevisionResponse(
                    r.Revision, r.MadeAt, makers.GetValueOrDefault(r.MadeBy), r.Note, r.NetAmount)),
            ],
            await PartiesAsync(quotation, company, cancellationToken),
            profile.AdvancePercent,
            decision?.Conditions,
            quotation.RejectedReason,
            quotation.SentAt,
            quotation.SentChannel,
            quotation.SentTo,
            agreement is null ? null : new QuotationAgreementLink(agreement.Id, agreement.Number, agreement.Status.ToString()),
            [.. company.Contacts.OrderBy(c => c.FullName).Select(c => new QuotationContact(c.Id, c.FullName, c.Role, !string.IsNullOrWhiteSpace(c.Email)))],
            new QuotationRights(
                Edit: draft && mayChange,
                Delete: draft && await CanAsync(Permissions.Quotation.Update, quotation, cancellationToken),
                Send: draft && mayChange,
                ApproveDiscount: needsApproval && quotation.Status is not (QuotationStatus.Accepted or QuotationStatus.Rejected)
                    && await access.ScopeAsync(Permissions.Quotation.ApproveDiscount, cancellationToken) is not null,
                Reject: quotation.IsOpen && mayChange,
                Revise: quotation.IsOpen && mayChange,
                Accept: quotation.IsOpen && !expired && !needsApproval && agreement is null && mayChange));
    }

    private sealed record QuotationNames(
        IReadOnlyDictionary<Guid, string> Companies,
        IReadOnlyDictionary<Guid, string> Facilities,
        IReadOnlyDictionary<string, string> Schemes,
        IReadOnlyDictionary<Guid, string> Users,
        DateOnly Today);
}
