using Crm.Clients.Application.Abstractions;
using Crm.Clients.Application.Companies;
using Crm.Clients.Application.Facilities;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Companies;
using Crm.Clients.Domain.Enrollments;
using Crm.Clients.Domain.Facilities;
using Crm.Clients.Domain.Leads;
using Crm.Identity.Contracts;
using Crm.Portals.Contracts;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;
using Crm.SharedKernel.Security;
using FluentValidation;

namespace Crm.Clients.Application.Enrollments;

/// <summary>Who is applying, and for whom the records are kept.</summary>
/// <param name="UserId">The member of staff filling in the application. Null when the client does it from a link.</param>
/// <param name="ResponsibleUserId">Owns what is created when nobody else does: the staff member, or whoever sent the link.</param>
/// <param name="Source">Set for a client link. Otherwise it follows from whether a lead is being converted.</param>
internal sealed record ApplicationActor(
    Guid? UserId, Guid ResponsibleUserId, EnrollmentSource? Source, ConsentOrigin Origin, string? BuyerName, DateOnly? ReportNeededBy);

/// <summary>
/// Takes one enrollment application and saves the client, facility, contacts, consent, KYC
/// documents and the enrollment together (SRS FR-ENR-01 to FR-ENR-06).
/// </summary>
public sealed class EnrollmentApplicationService(
    IEnrollmentRepository enrollments,
    ICompanyRepository companies,
    IFacilityRepository facilities,
    ILeadRepository leads,
    IClientsUnitOfWork unitOfWork,
    ClientAccess access,
    FacilityService facilityService,
    KycService kyc,
    EnrollmentService reader,
    ISchemeDirectory schemes,
    IFileStore files,
    IValidator<EnrollmentApplicationRequest> validator,
    IAuditTrail audit)
{
    public const int MaxDocuments = 8;

    /// <param name="uploads">The attached files by the key each document row names.</param>
    public async Task<Result<EnrollmentResponse>> CreateAsync(
        EnrollmentApplicationRequest request,
        IReadOnlyDictionary<string, KycUploadFile> uploads,
        ConsentOrigin origin,
        CancellationToken cancellationToken)
    {
        var actor = new ApplicationActor(access.UserId, access.UserId, null, origin, null, null);
        var created = await SubmitAsync(request, uploads, actor, null, cancellationToken);
        return created.IsFailure ? created.Error! : await reader.ToResponseAsync(created.Value, cancellationToken);
    }

    /// <param name="beforeSave">Runs once everything is ready, so the caller's own change is saved in the same step.</param>
    internal async Task<Result<Enrollment>> SubmitAsync(
        EnrollmentApplicationRequest request,
        IReadOnlyDictionary<string, KycUploadFile> uploads,
        ApplicationActor actor,
        Action<Enrollment>? beforeSave,
        CancellationToken cancellationToken)
    {
        Lead? lead = null;
        if (request.LeadId is { } leadId)
        {
            lead = await FindLeadAsync(leadId, cancellationToken);
            if (lead is null || lead.Stage == LeadStage.Converted)
            {
                return lead is null ? ClientsErrors.LeadNotFound : ClientsErrors.LeadAlreadyConverted;
            }
        }

        var owner = lead?.OwnerId ?? actor.ResponsibleUserId;
        request = Normalise(request, owner);
        var checkedShape = await validator.ValidateAsync(request, cancellationToken);
        if (!checkedShape.IsValid)
        {
            return Error.Validation(
                "request.invalid", "Some fields need your attention.",
                checkedShape.Errors.GroupBy(e => e.PropertyName).ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        if (request.LastAuditOn is { } lastAudit && lastAudit > access.Today)
        {
            return ClientsErrors.Field("enrollments.last_audit_in_future", nameof(request.LastAuditOn), "The last audit cannot be in the future.");
        }

        var scheme = (await schemes.ListAsync(cancellationToken))
            .FirstOrDefault(s => s.IsLive && string.Equals(s.Code, request.SchemeCode!.Trim(), StringComparison.OrdinalIgnoreCase));
        if (scheme is null)
        {
            return ClientsErrors.Field("enrollments.scheme_unknown", nameof(request.SchemeCode), "Choose a scheme.");
        }

        var (company, companyError) = await ResolveCompanyAsync(request, cancellationToken);
        if (company is null)
        {
            return companyError!;
        }

        var (facility, facilityError) = await ResolveFacilityAsync(request, company, scheme.Code, cancellationToken);
        if (facility is null)
        {
            return facilityError!;
        }

        var payerId = company.Id;
        if (request.PayingCompanyId is { } brandId && brandId != company.Id)
        {
            var brand = await companies.FindAsync(brandId, cancellationToken);
            if (brand is null || brand.Relationship != CompanyRelationship.Brand)
            {
                return ClientsErrors.Field("enrollments.payer_invalid", nameof(request.PayingCompanyId), "Choose the paying brand.");
            }

            payerId = brandId;
        }

        var (people, peopleError) = ReadContacts(request, lead);
        if (peopleError is not null)
        {
            return peopleError;
        }

        var (documents, documentError) = ReadDocuments(request, uploads);
        if (documentError is not null)
        {
            return documentError;
        }

        var now = access.Now;
        var number = await enrollments.NextNumberAsync(access.Today.Year, cancellationToken);
        var enrollment = Enrollment.Create(
            number,
            company.Id,
            new EnrollmentDetails(
                facility.Id, scheme.Code, payerId, company.OwnerId ?? owner,
                actor.Source ?? (lead is null ? EnrollmentSource.ExistingClient : EnrollmentSource.Lead), request.ScopeNotes),
            new EnrollmentPlan(request.PreferredFrom, request.PreferredTo, request.LastAuditOn, actor.BuyerName, actor.ReportNeededBy),
            lead?.Id,
            actor.UserId,
            now);
        if (!request.SaveAsDraft)
        {
            enrollment.Submit(actor.UserId, access.Today, now);
        }

        foreach (var person in people)
        {
            company.AddContact(person, actor.ResponsibleUserId, now);
        }

        foreach (var purpose in Purposes(request.Consent!))
        {
            enrollments.AddConsent(new ConsentRecord(
                company.Id, enrollment.Id, request.Consent!.GivenBy, purpose, Lead.PrivacyNoticeVersion, request.Consent.Channel,
                actor.Origin, actor.UserId, now));
        }

        lead?.MarkConverted(now);

        List<Guid> storedFiles = [];
        try
        {
            foreach (var document in documents)
            {
                storedFiles.Add((await kyc.AttachAsync(company, document, actor.ResponsibleUserId, cancellationToken)).FileId);
            }

            if (request.Company is not null)
            {
                companies.Add(company);
            }

            if (request.Facility is not null)
            {
                facilities.Add(facility);
            }

            enrollments.Add(enrollment);
            beforeSave?.Invoke(enrollment);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Nothing was saved, so the files that were stored for it must not be left behind.
            foreach (var fileId in storedFiles)
            {
                await files.DeleteAsync(fileId, CancellationToken.None);
            }

            throw;
        }

        if (request.Company is not null)
        {
            await audit.WriteAsync(new AuditRecord("Create", CompanyService.EntityType, company.TradeName, company.Id, $"Created with {number}."), cancellationToken);
        }

        if (request.Facility is not null)
        {
            await audit.WriteAsync(new AuditRecord("Create", "Facility", facility.Name, facility.Id, $"Created with {number}."), cancellationToken);
        }

        await audit.WriteAsync(
            new AuditRecord(
                "Create", EnrollmentService.EntityType, number, enrollment.Id,
                request.SaveAsDraft ? "Enrollment saved as a draft." : "Enrollment submitted."),
            cancellationToken);
        return enrollment;
    }

    /// <summary>Fills in what the server decides, so the shape check sees a complete request.</summary>
    private static EnrollmentApplicationRequest Normalise(EnrollmentApplicationRequest request, Guid owner)
    {
        var company = request.Company is null
            ? null
            : request.Company with
            {
                Relationship = nameof(CompanyRelationship.Factory),
                Status = nameof(CompanyStatus.Active),
                DataRegion = (ClientLists.EuCountries.Contains(request.Company.Country) ? DataRegion.EuropeanUnion : DataRegion.India).ToString(),
                OwnerId = owner,
                City = string.IsNullOrWhiteSpace(request.Company.City) ? request.Facility?.City : request.Company.City,
                Website = null,
            };
        return request with
        {
            Company = company,
            CompanyId = company is null ? request.CompanyId : null,
            FacilityId = request.Facility is null ? request.FacilityId : null,
        };
    }

    private static IEnumerable<ConsentPurpose> Purposes(ConsentInput consent)
    {
        yield return ConsentPurpose.AuditServices;
        if (consent.ShareReportWithBrand)
        {
            yield return ConsentPurpose.ShareReportWithBrand;
        }

        if (consent.Marketing)
        {
            yield return ConsentPurpose.Marketing;
        }
    }

    private static (IReadOnlyList<ContactDetails> People, Error? Error) ReadContacts(EnrollmentApplicationRequest request, Lead? lead)
    {
        List<ContactDetails> people = [];
        foreach (var (index, contact) in (request.Contacts ?? []).Index())
        {
            // A lead's contact arrives masked when the person converting it may not see it in full.
            var phone = MaskedInput.Resolve(contact.Phone, lead?.Phone, PersonalData.MaskPhone);
            var email = MaskedInput.Resolve(contact.Email, lead?.Email, PersonalData.MaskEmail);
            if (string.IsNullOrEmpty(phone) || string.IsNullOrEmpty(email))
            {
                return ([], ClientsErrors.Field(
                    "clients.masked_value", $"Contacts[{index}].{(string.IsNullOrEmpty(phone) ? "Phone" : "Email")}",
                    "Enter it in full, or leave the masked value unchanged."));
            }

            people.Add(new ContactDetails(contact.FullName, contact.Role, phone, email));
        }

        return (people, null);
    }

    private (IReadOnlyList<KycUpload> Documents, Error? Error) ReadDocuments(
        EnrollmentApplicationRequest request, IReadOnlyDictionary<string, KycUploadFile> uploads)
    {
        List<KycUpload> documents = [];
        foreach (var (index, row) in (request.Documents ?? []).Index())
        {
            if (string.IsNullOrWhiteSpace(row.FileKey))
            {
                continue;
            }

            if (!uploads.TryGetValue(row.FileKey, out var file))
            {
                return ([], ClientsErrors.Field("kyc.file_required", $"Documents[{index}].File", "Attach the scanned document."));
            }

            var upload = new KycUpload(row.Type, row.Number, null, row.ExpiresOn, file);
            if (kyc.Check(upload) is { } invalid)
            {
                return ([], invalid with { Details = invalid.Details?.ToDictionary(d => $"Documents[{index}].{d.Key}", d => d.Value) });
            }

            documents.Add(upload);
        }

        return documents.Count > MaxDocuments
            ? ([], Error.Validation("kyc.too_many", $"Attach {MaxDocuments} documents or fewer. Add the rest from the company page."))
            : (documents, null);
    }

    private async Task<Lead?> FindLeadAsync(Guid leadId, CancellationToken cancellationToken)
    {
        var lead = await leads.FindAsync(leadId, cancellationToken);
        return await access.ScopeAsync(Permissions.Leads.Read, cancellationToken) switch
        {
            PermissionScope.All => lead,
            PermissionScope.Own when lead?.OwnerId == access.UserId => lead,
            _ => null,
        };
    }

    private async Task<(Company? Company, Error? Error)> ResolveCompanyAsync(
        EnrollmentApplicationRequest request, CancellationToken cancellationToken)
    {
        if (request.Company is { } input)
        {
            var holder = await companies.FindByTaxIdAsync(input.TaxId!.Trim().ToUpperInvariant(), cancellationToken);
            return holder is null
                ? (Company.Create(CompanyService.ToDetails(input), access.Today, access.Now), null)
                : (null, ClientsErrors.Field(
                    "companies.tax_id_taken", "Company.TaxId",
                    $"{holder.LegalName} already uses this GSTIN. One company can have several facilities."));
        }

        var company = await companies.FindAsync(request.CompanyId!.Value, cancellationToken);
        if (company is null || company.Relationship == CompanyRelationship.Brand)
        {
            return (null, ClientsErrors.Field("enrollments.company_invalid", nameof(request.CompanyId), "Choose a company."));
        }

        // SRS NFR-PII-07: until the EU region is live, an EU client needs transfer permission.
        return company is { DataRegion: DataRegion.EuropeanUnion, EuTransferAllowed: false }
            ? (null, ClientsErrors.EuTransferNeeded)
            : (company, null);
    }

    private async Task<(Facility? Facility, Error? Error)> ResolveFacilityAsync(
        EnrollmentApplicationRequest request, Company company, string schemeCode, CancellationToken cancellationToken)
    {
        if (request.Facility is { } input)
        {
            return await facilityService.CheckPortalIdsAsync(input.PortalIds, null, "Facility.", cancellationToken) is { } taken
                ? (null, taken)
                : (FacilityService.Build(company.Id, input, access.Now), null);
        }

        var facility = await facilities.FindAsync(request.FacilityId!.Value, cancellationToken);
        if (facility is null || facility.CompanyId != company.Id)
        {
            return (null, ClientsErrors.Field("enrollments.facility_invalid", nameof(request.FacilityId), "Choose one of this client's facilities."));
        }

        return await enrollments.FindOpenAsync(facility.Id, schemeCode, cancellationToken) is { } open
            ? (null, ClientsErrors.EnrollmentAlreadyOpen(open.Number))
            : (facility, null);
    }
}
