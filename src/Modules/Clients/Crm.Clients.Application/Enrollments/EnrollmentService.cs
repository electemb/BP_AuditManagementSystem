using Crm.Clients.Application.Abstractions;
using Crm.Clients.Application.Companies;
using Crm.Clients.Application.Research;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Companies;
using Crm.Clients.Domain.Enrollments;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Directory;
using Crm.Portals.Contracts;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;

namespace Crm.Clients.Application.Enrollments;

/// <summary>Enrollments after they are created: reading, editing and moving between statuses (SRS FR-ENR-07).</summary>
public sealed class EnrollmentService(
    IEnrollmentRepository enrollments,
    IResearchRepository research,
    IQuotationRepository quotations,
    ICompanyRepository companies,
    IFacilityRepository facilities,
    ILeadRepository leads,
    IClientsUnitOfWork unitOfWork,
    ClientAccess access,
    IUserLookup users,
    ISchemeDirectory schemes,
    IAuditTrail audit)
{
    internal const string EntityType = "Enrollment";

    public async Task<IReadOnlyList<EnrollmentListItem>> ListAsync(Guid? companyId, CancellationToken cancellationToken)
    {
        var items = await enrollments.ListAsync(companyId, cancellationToken);
        var companyNames = await companies.GetTradeNamesAsync([.. items.Select(e => e.CompanyId).Distinct()], cancellationToken);
        var facilityNames = await facilities.GetNamesAsync([.. items.Select(e => e.FacilityId).Distinct()], cancellationToken);
        var owners = await users.GetNamesAsync([.. items.Where(e => e.OwnerId.HasValue).Select(e => e.OwnerId!.Value).Distinct()], cancellationToken);
        var schemeNames = (await schemes.ListAsync(cancellationToken)).ToDictionary(s => s.Code, s => s.Name, StringComparer.OrdinalIgnoreCase);
        return
        [
            .. items.Select(e => ToListItem(
                e, companyNames.GetValueOrDefault(e.CompanyId, string.Empty), facilityNames.GetValueOrDefault(e.FacilityId, string.Empty),
                schemeNames.GetValueOrDefault(e.SchemeCode, e.SchemeCode), e.OwnerId is { } owner ? owners.GetValueOrDefault(owner) : null)),
        ];
    }

    public async Task<Result<EnrollmentResponse>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var enrollment = await enrollments.FindAsync(id, cancellationToken);
        return enrollment is null ? ClientsErrors.EnrollmentNotFound : await ToResponseAsync(enrollment, cancellationToken);
    }

    public async Task<Result<EnrollmentResponse>> UpdateAsync(Guid id, EnrollmentUpdateRequest request, CancellationToken cancellationToken)
    {
        var enrollment = await enrollments.FindAsync(id, cancellationToken);
        if (enrollment is null)
        {
            return ClientsErrors.EnrollmentNotFound;
        }

        var scheme = request.SchemeCode.Trim().ToUpperInvariant();
        var changesApplication = request.FacilityId != enrollment.FacilityId
            || scheme != enrollment.SchemeCode
            || request.PayingCompanyId != enrollment.PayingCompanyId;
        if (changesApplication && !enrollment.IsLocked
            && await CheckApplicationAsync(enrollment, request, scheme, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var details = new EnrollmentDetails(
            request.FacilityId, scheme, request.PayingCompanyId, request.OwnerId,
            Enum.Parse<EnrollmentSource>(request.Source), request.ScopeNotes);
        if (!enrollment.Update(details, access.Now))
        {
            return ClientsErrors.EnrollmentLocked;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, enrollment.Number, enrollment.Id, "Enrollment updated."), cancellationToken);
        return await ToResponseAsync(enrollment, cancellationToken);
    }

    public Task<Result<EnrollmentResponse>> SubmitAsync(Guid id, CancellationToken cancellationToken) => MoveAsync(
        id, e => e.Submit(access.UserId, access.Today, access.Now), ClientsErrors.EnrollmentNotDraft, "Enrollment submitted.", null, cancellationToken);

    public Task<Result<EnrollmentResponse>> PutOnHoldAsync(Guid id, ReasonRequest request, CancellationToken cancellationToken) => MoveAsync(
        id, e => e.PutOnHold(request.Reason, access.UserId, access.Now), ClientsErrors.EnrollmentCannotHold, "Put on hold.",
        request.Reason.Trim(), cancellationToken);

    public Task<Result<EnrollmentResponse>> ResumeAsync(Guid id, CancellationToken cancellationToken) => MoveAsync(
        id, e => e.Resume(access.UserId, access.Now), ClientsErrors.EnrollmentNotOnHold, "Resumed.", null, cancellationToken);

    /// <summary>Only an enrollment that research has not touched can be deleted. Its lead, if any, is open again.</summary>
    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var enrollment = await enrollments.FindAsync(id, cancellationToken);
        if (enrollment is null)
        {
            return ClientsErrors.EnrollmentNotFound;
        }

        if (enrollment.IsLocked)
        {
            return ClientsErrors.EnrollmentInUse;
        }

        if (enrollment.LeadId is { } leadId && await leads.FindAsync(leadId, cancellationToken) is { } lead)
        {
            lead.ReopenAfterEnrollmentRemoved(access.Now);
        }

        enrollments.Remove(enrollment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Delete", EntityType, enrollment.Number, enrollment.Id), cancellationToken);
        return Result.Success();
    }

    internal async Task<EnrollmentResponse> ToResponseAsync(Enrollment enrollment, CancellationToken cancellationToken)
    {
        var company = await companies.FindAsync(enrollment.CompanyId, cancellationToken)
            ?? throw new InvalidOperationException($"Enrollment {enrollment.Number} has no company.");
        var facility = await facilities.FindAsync(enrollment.FacilityId, cancellationToken)
            ?? throw new InvalidOperationException($"Enrollment {enrollment.Number} has no facility.");
        var payer = enrollment.PayingCompanyId == company.Id
            ? company.LegalName
            : (await companies.FindAsync(enrollment.PayingCompanyId, cancellationToken))?.LegalName ?? string.Empty;
        var scheme = (await schemes.ListAsync(cancellationToken))
            .FirstOrDefault(s => string.Equals(s.Code, enrollment.SchemeCode, StringComparison.OrdinalIgnoreCase));

        Guid[] ids =
        [
            .. company.KycDocuments.Where(d => d.VerifiedBy.HasValue).Select(d => d.VerifiedBy!.Value)
                .Append(enrollment.OwnerId ?? Guid.Empty).Where(g => g != Guid.Empty).Distinct(),
        ];
        var names = await users.GetNamesAsync(ids, cancellationToken);
        var today = access.Today;
        return new EnrollmentResponse(
            ToListItem(
                enrollment, company.TradeName, facility.Name, scheme?.Name ?? enrollment.SchemeCode,
                enrollment.OwnerId is { } owner ? names.GetValueOrDefault(owner) : null),
            company.LegalName,
            payer,
            enrollment.HoldReason,
            enrollment.StatusBeforeHold?.ToString(),
            facility.Workers,
            facility.Processes,
            scheme?.FacilityIdLabel ?? "Portal ID",
            facility.PortalIds.FirstOrDefault(p => p.SchemeCode == enrollment.SchemeCode)?.Value,
            enrollment.PreferredFrom,
            enrollment.PreferredTo,
            enrollment.LastAuditOn,
            enrollment.BuyerName,
            enrollment.ReportNeededBy,
            await access.CanOpenKycAsync(company.OwnerId, cancellationToken),
            [.. company.KycDocuments.OrderBy(d => d.UploadedAt).Select(d => KycService.ToResponse(d, names, today))],
            [.. (await enrollments.ListConsentsAsync(company.Id, cancellationToken)).Select(CompanyService.ToResponse)],
            await ResearchOfAsync(enrollment, cancellationToken),
            await QuotationOfAsync(enrollment, cancellationToken));
    }

    /// <summary>The quotation made for this enrollment, for those who may read quotations.</summary>
    private async Task<EnrollmentQuotation?> QuotationOfAsync(Enrollment enrollment, CancellationToken cancellationToken)
    {
        if (enrollment.Status != EnrollmentStatus.Approved
            || await access.ScopeAsync(Permissions.Quotation.Read, cancellationToken) is null)
        {
            return null;
        }

        var quotation = (await quotations.LiveByEnrollmentAsync([enrollment.Id], cancellationToken)).GetValueOrDefault(enrollment.Id);
        return quotation is null
            ? null
            : new EnrollmentQuotation(quotation.Id, quotation.Number, Commercial.QuotationService.StatusOf(quotation, access.Today));
    }

    /// <summary>The research on this enrollment, for those who may see at least its result.</summary>
    private async Task<EnrollmentResearch?> ResearchOfAsync(Enrollment enrollment, CancellationToken cancellationToken)
    {
        var view = await access.ResearchViewAsync(cancellationToken);
        if (view == ResearchView.None || !enrollment.IsLocked)
        {
            return null;
        }

        var file = await research.FindByEnrollmentAsync(enrollment.Id, cancellationToken);
        return file is null ? null : new EnrollmentResearch(file.Id, ResearchService.StatusOf(file), view == ResearchView.Findings);
    }

    private static EnrollmentListItem ToListItem(
        Enrollment enrollment, string companyName, string facilityName, string schemeName, string? ownerName) => new(
        enrollment.Id, enrollment.Number, enrollment.CompanyId, companyName, enrollment.FacilityId, facilityName,
        enrollment.SchemeCode, schemeName, enrollment.PayingCompanyId, enrollment.Source.ToString(), enrollment.SubmittedOn,
        enrollment.OwnerId, ownerName, enrollment.Status.ToString(), enrollment.ScopeNotes, enrollment.IsLocked,
        enrollment.CanBePutOnHold);

    private async Task<Error?> CheckApplicationAsync(
        Enrollment enrollment, EnrollmentUpdateRequest request, string scheme, CancellationToken cancellationToken)
    {
        var facility = await facilities.FindAsync(request.FacilityId, cancellationToken);
        if (facility is null || facility.CompanyId != enrollment.CompanyId)
        {
            return ClientsErrors.Field("enrollments.facility_invalid", nameof(request.FacilityId), "Choose one of this client's facilities.");
        }

        if (!(await schemes.ListAsync(cancellationToken)).Any(s => string.Equals(s.Code, scheme, StringComparison.OrdinalIgnoreCase)))
        {
            return ClientsErrors.Field("enrollments.scheme_unknown", nameof(request.SchemeCode), "Choose a scheme.");
        }

        if (request.PayingCompanyId != enrollment.CompanyId)
        {
            var payer = await companies.FindAsync(request.PayingCompanyId, cancellationToken);
            if (payer is null || payer.Relationship != CompanyRelationship.Brand)
            {
                return ClientsErrors.Field(
                    "enrollments.payer_invalid", nameof(request.PayingCompanyId), "Choose the client itself or a paying brand.");
            }
        }

        var open = await enrollments.FindOpenAsync(request.FacilityId, scheme, cancellationToken);
        return open is not null && open.Id != enrollment.Id ? ClientsErrors.EnrollmentAlreadyOpen(open.Number) : null;
    }

    private async Task<Result<EnrollmentResponse>> MoveAsync(
        Guid id, Func<Enrollment, bool> move, Error refused, string detail, string? reason, CancellationToken cancellationToken)
    {
        var enrollment = await enrollments.FindAsync(id, cancellationToken);
        if (enrollment is null)
        {
            return ClientsErrors.EnrollmentNotFound;
        }

        if (!move(enrollment))
        {
            return refused;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, enrollment.Number, enrollment.Id, detail, reason), cancellationToken);
        return await ToResponseAsync(enrollment, cancellationToken);
    }
}
