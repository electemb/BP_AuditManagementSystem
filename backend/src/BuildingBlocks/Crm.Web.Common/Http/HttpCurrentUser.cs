using System.Security.Claims;
using Crm.SharedKernel.Security;
using Microsoft.AspNetCore.Http;

namespace Crm.Web.Common.Http;

/// <summary>Claim names used in access tokens.</summary>
public static class CrmClaimTypes
{
    public const string Subject = "sub";
    public const string SessionId = "sid";
    public const string Role = "role";
    public const string Name = "name";
    public const string Email = "email";
    public const string UserType = "user_type";
    public const string AuthenticationMethod = "amr";
}

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId => ReadGuid(CrmClaimTypes.Subject);

    public Guid? SessionId => ReadGuid(CrmClaimTypes.SessionId);

    public IReadOnlyCollection<string> Roles =>
        Principal is null ? [] : [.. Principal.FindAll(CrmClaimTypes.Role).Select(c => c.Value)];

    private Guid? ReadGuid(string claimType) =>
        Guid.TryParse(Principal?.FindFirstValue(claimType), out var value) ? value : null;
}
