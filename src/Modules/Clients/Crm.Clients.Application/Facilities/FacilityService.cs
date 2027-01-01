using Crm.Clients.Application.Abstractions;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Companies;
using Crm.Clients.Domain.Facilities;
using Crm.Portals.Contracts;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;

namespace Crm.Clients.Application.Facilities;

/// <summary>Factories we audit, with their location pin and one ID per scheme portal.</summary>
public sealed class FacilityService(
    IFacilityRepository facilities,
    ICompanyRepository companies,
    IEnrollmentRepository enrollments,
    IClientsUnitOfWork unitOfWork,
    ClientAccess access,
    ISchemeDirectory schemes,
    IAuditTrail audit)
{
    private const string EntityType = "Facility";

    public async Task<IReadOnlyList<FacilityResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var items = await facilities.ListAsync(null, cancellationToken);
        var names = await companies.GetTradeNamesAsync([.. items.Select(f => f.CompanyId).Distinct()], cancellationToken);
        return [.. items.Select(f => ToResponse(f, names.GetValueOrDefault(f.CompanyId, string.Empty)))];
    }

    public async Task<Result<FacilityResponse>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var facility = await facilities.FindAsync(id, cancellationToken);
        return facility is null ? ClientsErrors.FacilityNotFound : await ToResponseAsync(facility, cancellationToken);
    }

    public async Task<Result<FacilityResponse>> CreateAsync(FacilityRequest request, CancellationToken cancellationToken)
    {
        if (await CheckAsync(request, null, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var facility = Build(request.CompanyId, request, access.Now);
        facilities.Add(facility);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Create", EntityType, facility.Name, facility.Id), cancellationToken);
        return await ToResponseAsync(facility, cancellationToken);
    }

    public async Task<Result<FacilityResponse>> UpdateAsync(Guid id, FacilityRequest request, CancellationToken cancellationToken)
    {
        var facility = await facilities.FindAsync(id, cancellationToken);
        if (facility is null)
        {
            return ClientsErrors.FacilityNotFound;
        }

        // A facility stays with its company; only its own details change here.
        request = request with { CompanyId = facility.CompanyId };
        if (await CheckAsync(request, id, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        facility.Update(ToDetails(request), access.Now);
        Apply(facility, request);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, facility.Name, facility.Id), cancellationToken);
        return await ToResponseAsync(facility, cancellationToken);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var facility = await facilities.FindAsync(id, cancellationToken);
        if (facility is null)
        {
            return ClientsErrors.FacilityNotFound;
        }

        var linked = await enrollments.CountForFacilityAsync(id, cancellationToken);
        if (linked > 0)
        {
            return ClientsErrors.FacilityInUse(facility.Name, linked);
        }

        facilities.Remove(facility);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Delete", EntityType, facility.Name, facility.Id), cancellationToken);
        return Result.Success();
    }

    internal static FacilityResponse ToResponse(Facility facility, string companyName) => new(
        facility.Id, facility.CompanyId, companyName, facility.Name, facility.Type, facility.Products, facility.Workers,
        facility.ManDays, facility.Processes, facility.WastewaterTreatedOnSite, facility.Address, facility.City,
        facility.PostalCode, facility.Latitude, facility.Longitude,
        [.. facility.PortalIds.Select(p => new PortalIdValue(p.SchemeCode, p.Value))],
        [.. facility.Blackouts.Select(b => new BlackoutValue(b.StartsOn, b.EndsOn, b.Reason))]);

    /// <summary>A new facility from a request that has already been checked. The caller adds and saves it.</summary>
    internal static Facility Build(Guid companyId, FacilityRequest request, DateTimeOffset now)
    {
        var facility = Facility.Create(companyId, ToDetails(request), now);
        Apply(facility, request);
        return facility;
    }

    /// <summary>One ID per facility on each portal: a repeated ID is refused, naming the facility that holds it.</summary>
    /// <param name="fieldPrefix">Where the portal IDs sit in the request, so the error lands on the right box.</param>
    internal async Task<Error?> CheckPortalIdsAsync(
        IReadOnlyList<PortalIdValue>? portalIds, Guid? ownId, string fieldPrefix, CancellationToken cancellationToken)
    {
        var known = (await schemes.ListAsync(cancellationToken)).Select(s => s.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var id in (portalIds ?? []).Where(p => !string.IsNullOrWhiteSpace(p.Value)))
        {
            var field = $"{fieldPrefix}portalIds.{id.SchemeCode.ToUpperInvariant()}";
            if (!known.Contains(id.SchemeCode))
            {
                return ClientsErrors.Field("facilities.scheme_unknown", field, "This scheme does not exist.");
            }

            var holder = await facilities.FindByPortalIdAsync(id.SchemeCode.ToUpperInvariant(), id.Value!.Trim(), cancellationToken);
            if (holder is not null && holder.Id != ownId)
            {
                var names = await companies.GetTradeNamesAsync([holder.CompanyId], cancellationToken);
                return ClientsErrors.Field(
                    "facilities.portal_id_taken", field,
                    $"This ID belongs to {holder.Name} of {names.GetValueOrDefault(holder.CompanyId)}. Open that facility instead.");
            }
        }

        return null;
    }

    private static FacilityDetails ToDetails(FacilityRequest request) => new(
        request.Name, request.Type, request.Products, request.Workers, request.Processes ?? [],
        request.WastewaterTreatedOnSite, request.Address, request.City, request.PostalCode, request.Latitude, request.Longitude);

    private static void Apply(Facility facility, FacilityRequest request)
    {
        facility.SetPortalIds((request.PortalIds ?? []).Select(p => KeyValuePair.Create(p.SchemeCode, p.Value)));
        facility.SetBlackouts((request.Blackouts ?? []).Select(b => new FacilityBlackout(b.StartsOn, b.EndsOn, b.Reason)));
    }

    private async Task<Error?> CheckAsync(FacilityRequest request, Guid? ownId, CancellationToken cancellationToken)
    {
        var company = await companies.FindAsync(request.CompanyId, cancellationToken);
        if (company is null || company.Relationship == CompanyRelationship.Brand)
        {
            return ClientsErrors.Field(
                "facilities.company_invalid", nameof(request.CompanyId),
                company is null ? "Choose a company." : "A paying brand has no facilities. Choose the company that owns the factory.");
        }

        return await CheckPortalIdsAsync(request.PortalIds, ownId, string.Empty, cancellationToken);
    }

    private async Task<FacilityResponse> ToResponseAsync(Facility facility, CancellationToken cancellationToken)
    {
        var names = await companies.GetTradeNamesAsync([facility.CompanyId], cancellationToken);
        return ToResponse(facility, names.GetValueOrDefault(facility.CompanyId, string.Empty));
    }
}
