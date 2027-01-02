using Crm.Clients.Application;
using Crm.Identity.Contracts;
using Crm.Web.Common.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Crm.Clients.Endpoints;

public static class ClientsEndpoints
{
    /// <summary>Maps leads, companies, facilities and enrollments under the given versioned API group, for example /api/v1.</summary>
    public static IEndpointRouteBuilder MapClientsEndpoints(this IEndpointRouteBuilder api)
    {
        LeadEndpoints.Map(api);
        CompanyEndpoints.Map(api);
        FacilityEndpoints.Map(api);
        EnrollmentEndpoints.Map(api);
        ResearchEndpoints.Map(api);
        CommercialEndpoints.Map(api);
        BillingEndpoints.Map(api);
        PrivacyEndpoints.Map(api);

        // Either module's readers fill in forms, so either permission opens the choices.
        api.MapGet("/clients/options", async (ClientOptionsService options, CancellationToken ct) =>
                Results.Ok(await options.GetAsync(ct)))
            .WithTags("Clients")
            .RequireAuthorization(policy => policy.RequireAuthenticatedUser().AddRequirements(
                new AnyPermissionRequirement([Permissions.Leads.Read, Permissions.Enrollment.Read])));
        return api;
    }
}
