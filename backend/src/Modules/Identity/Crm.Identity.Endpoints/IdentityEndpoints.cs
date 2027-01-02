using Microsoft.AspNetCore.Routing;

namespace Crm.Identity.Endpoints;

public static class IdentityEndpoints
{
    /// <summary>Name of the rate-limit policy the host must define for sign-in endpoints.</summary>
    public const string AuthRateLimitPolicy = "auth";

    /// <summary>Maps the identity module under the given versioned API group, for example /api/v1.</summary>
    public static IEndpointRouteBuilder MapIdentityEndpoints(this IEndpointRouteBuilder api)
    {
        AuthEndpoints.Map(api);
        AccountEndpoints.Map(api);
        AdminEndpoints.Map(api);
        return api;
    }
}
