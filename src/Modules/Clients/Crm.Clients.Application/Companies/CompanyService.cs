using Crm.Clients.Application.Abstractions;
using Crm.Clients.Application.Facilities;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Companies;
using Crm.Identity.Contracts.Directory;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;
using Crm.SharedKernel.Security;

namespace Crm.Clients.Application.Companies;

/// <summary>Companies and the people at them (SRS FR-ENR client master data).</summary>
public sealed class CompanyService(
    ICompanyRepository companies,
    IFacilityRepository facilities,
    IEnrollmentRepository enrollments,
    IClientsUnitOfWork unitOfWork,
    ClientAccess access,
    IUserLookup users,
    IFileStore files,
    IAuditTrail audit)
{
    internal const string EntityType = "Company";

    public async Task<IReadOnlyList<CompanyListItem>> ListAsync(CancellationToken cancellationToken)
    {
        var items = await companies.ListAsync(cancellationToken);
        var counts = await facilities.CountByCompanyAsync(cancellationToken);
        var names = await users.GetNamesAsync([.. items.Where(c => c.OwnerId.HasValue).Select(c => c.OwnerId!.Value).Distinct()], cancellationToken);
        var today = access.Today;
        return
        [
            .. items.Select(c => new CompanyListItem(
                c.Id, c.LegalName, c.TradeName, c.Relationship.ToString(), c.TaxId, c.Country, c.State, c.City,
                c.Website, c.EuTransferAllowed, counts.GetValueOrDefault(c.Id), c.Risk.ToString(), c.Status.ToString(), c.OwnerId,
                c.OwnerId is { } owner ? names.GetValueOrDefault(owner) : null, c.DataRegion.ToString(), c.ClientSince,
                c.KycDocuments.Any(d => d.IsExpiringOn(today)))),
        ];
    }

    public async Task<Result<CompanyResponse>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var company = await companies.FindAsync(id, cancellationToken);
        return company is null ? ClientsErrors.CompanyNotFound : await ToResponseAsync(company, cancellationToken);
    }

    public async Task<Result<CompanyResponse>> CreateAsync(CompanyRequest request, CancellationToken cancellationToken)
    {
        if (await FindTaxIdOwnerAsync(request, null, cancellationToken) is { } duplicate)
        {
            return duplicate;
        }

        var company = Company.Create(ToDetails(request), access.Today, access.Now);
        companies.Add(company);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Create", EntityType, company.TradeName, company.Id), cancellationToken);
        return await ToResponseAsync(company, cancellationToken);
    }

    public async Task<Result<CompanyResponse>> UpdateAsync(Guid id, CompanyRequest request, CancellationToken cancellationToken)
    {
        var company = await companies.FindAsync(id, cancellationToken);
        if (company is null)
        {
            return ClientsErrors.CompanyNotFound;
        }

        if (await FindTaxIdOwnerAsync(request, id, cancellationToken) is { } duplicate)
        {
            return duplicate;
        }

        company.Update(ToDetails(request), access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, company.TradeName, company.Id), cancellationToken);
        return await ToResponseAsync(company, cancellationToken);
    }

    /// <summary>The alternative to deleting a company that other records depend on.</summary>
    public async Task<Result> MarkInactiveAsync(Guid id, CancellationToken cancellationToken)
    {
        var company = await companies.FindAsync(id, cancellationToken);
        if (company is null)
        {
            return ClientsErrors.CompanyNotFound;
        }

        company.MarkInactive(access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, company.TradeName, company.Id, "Marked as inactive."), cancellationToken);
        return Result.Success();
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var company = await companies.FindAsync(id, cancellationToken);
        if (company is null)
        {
            return ClientsErrors.CompanyNotFound;
        }

        var linked = (await facilities.ListAsync(id, cancellationToken)).Count;
        if (linked > 0)
        {
            return ClientsErrors.CompanyInUse(company.TradeName, linked);
        }

        var paidFor = await enrollments.CountForCompanyAsync(id, cancellationToken);
        if (paidFor > 0)
        {
            return ClientsErrors.CompanyPaysFor(company.TradeName, paidFor);
        }

        Guid[] fileIds = [.. company.KycDocuments.Select(d => d.FileId)];
        companies.Remove(company);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        foreach (var fileId in fileIds)
        {
            await files.DeleteAsync(fileId, cancellationToken);
        }

        await audit.WriteAsync(
            new AuditRecord(
                "Delete", EntityType, company.TradeName, company.Id,
                $"{company.Contacts.Count} contacts and {fileIds.Length} KYC documents removed with it."),
            cancellationToken);
        return Result.Success();
    }

    public async Task<Result<ContactResponse>> SaveContactAsync(
        Guid companyId, Guid? contactId, ContactRequest request, CancellationToken cancellationToken)
    {
        var company = await companies.FindAsync(companyId, cancellationToken);
        if (company is null)
        {
            return ClientsErrors.CompanyNotFound;
        }

        var contact = contactId is null ? null : company.Contacts.SingleOrDefault(c => c.Id == contactId);
        if (contactId is not null && contact is null)
        {
            return ClientsErrors.ContactNotFound;
        }

        if (contact is null && !request.Consent)
        {
            return ClientsErrors.Field("companies.consent_required", nameof(request.Consent), "Record consent before saving personal details.");
        }

        var phone = MaskedInput.Resolve(request.Phone, contact?.Phone, PersonalData.MaskPhone);
        var email = MaskedInput.Resolve(request.Email, contact?.Email, PersonalData.MaskEmail);
        if (string.IsNullOrEmpty(phone) || email is null)
        {
            return ClientsErrors.Field(
                "clients.masked_value", nameof(request.Phone), "Enter the full number, or leave the masked value unchanged.");
        }

        var details = new ContactDetails(request.FullName, request.Role, phone, email);
        if (contact is null)
        {
            contact = company.AddContact(details, access.UserId, access.Now);
        }
        else
        {
            contact.Update(details);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord(contactId is null ? "Create" : "Update", "Contact", $"{contact.FullName}, {company.TradeName}", contact.Id),
            cancellationToken);
        return ToResponse(contact);
    }

    public async Task<Result> RemoveContactAsync(Guid companyId, Guid contactId, CancellationToken cancellationToken)
    {
        var company = await companies.FindAsync(companyId, cancellationToken);
        var contact = company?.Contacts.SingleOrDefault(c => c.Id == contactId);
        if (company is null || contact is null)
        {
            return company is null ? ClientsErrors.CompanyNotFound : ClientsErrors.ContactNotFound;
        }

        company.RemoveContact(contactId);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Delete", "Contact", $"{contact.FullName}, {company.TradeName}", contactId), cancellationToken);
        return Result.Success();
    }

    public async Task<Result<RevealResponse>> RevealContactAsync(
        Guid companyId, Guid contactId, RevealRequest request, CancellationToken cancellationToken)
    {
        var company = await companies.FindAsync(companyId, cancellationToken);
        var contact = company?.Contacts.SingleOrDefault(c => c.Id == contactId);
        if (company is null || contact is null)
        {
            return company is null ? ClientsErrors.CompanyNotFound : ClientsErrors.ContactNotFound;
        }

        if (!await access.CanUnmaskAsync(company.OwnerId, cancellationToken))
        {
            return ClientsErrors.UnmaskNotAllowed;
        }

        await audit.WriteAsync(
            new AuditRecord(
                "Reveal", "Contact", $"{contact.FullName}, {company.TradeName}", contact.Id,
                $"Showed the {request.Field} in full.", request.Reason.Trim()),
            cancellationToken);
        return new RevealResponse((request.Field == "phone" ? contact.Phone : contact.Email) ?? string.Empty);
    }

    internal static CompanyDetails ToDetails(CompanyRequest request) => new(
        request.LegalName, request.TradeName ?? string.Empty, Enum.Parse<CompanyRelationship>(request.Relationship),
        request.Country, request.State, request.City, request.TaxId, request.Website, request.OwnerId,
        Enum.Parse<CompanyStatus>(request.Status), Enum.Parse<DataRegion>(request.DataRegion), request.EuTransferAllowed);

    private static ContactResponse ToResponse(Contact contact) => new(
        contact.Id, contact.FullName, contact.Role, PersonalData.MaskPhone(contact.Phone), PersonalData.MaskEmail(contact.Email));

    internal static ConsentResponse ToResponse(Domain.Enrollments.ConsentRecord consent) => new(
        consent.Id, consent.Purpose.ToString(), consent.SubjectName, consent.Channel, consent.NoticeVersion, consent.GrantedAt);

    private async Task<Error?> FindTaxIdOwnerAsync(CompanyRequest request, Guid? ownId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.TaxId))
        {
            return null;
        }

        var holder = await companies.FindByTaxIdAsync(request.TaxId.Trim().ToUpperInvariant(), cancellationToken);
        return holder is null || holder.Id == ownId
            ? null
            : ClientsErrors.Field(
                "companies.tax_id_taken", nameof(request.TaxId),
                $"This GSTIN belongs to {holder.TradeName}. Add a facility to that company instead.");
    }

    private async Task<CompanyResponse> ToResponseAsync(Company company, CancellationToken cancellationToken)
    {
        Guid[] ids =
        [
            .. company.KycDocuments.Where(d => d.VerifiedBy.HasValue).Select(d => d.VerifiedBy!.Value)
                .Append(company.OwnerId ?? Guid.Empty).Where(g => g != Guid.Empty).Distinct(),
        ];
        var names = await users.GetNamesAsync(ids, cancellationToken);
        var today = access.Today;
        var sites = await facilities.ListAsync(company.Id, cancellationToken);
        return new CompanyResponse(
            company.Id, company.LegalName, company.TradeName, company.Relationship.ToString(), company.TaxId, company.Country,
            company.State, company.City, company.Website, company.Risk.ToString(), company.Status.ToString(), company.OwnerId,
            company.OwnerId is { } owner ? names.GetValueOrDefault(owner) : null, company.DataRegion.ToString(),
            company.EuTransferAllowed, company.ClientSince,
            await access.CanUnmaskAsync(company.OwnerId, cancellationToken),
            await access.CanOpenKycAsync(company.OwnerId, cancellationToken),
            [.. company.Contacts.OrderBy(c => c.FullName).Select(ToResponse)],
            [.. company.KycDocuments.OrderBy(d => d.UploadedAt).Select(d => KycService.ToResponse(d, names, today))],
            [.. sites.Select(f => FacilityService.ToResponse(f, company.TradeName))],
            [.. (await enrollments.ListConsentsAsync(company.Id, cancellationToken)).Select(ToResponse)]);
    }
}
