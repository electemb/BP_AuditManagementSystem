using Crm.Identity.Application.Abstractions;
using Crm.Identity.Domain.Sessions;
using Microsoft.AspNetCore.Http;

namespace Crm.Identity.Endpoints;

internal static class ClientContextFactory
{
    /// <summary>Sent by first-party clients to say what they are: "web", "mobile" or "api". Defaults to "api".</summary>
    public const string ClientTypeHeader = "X-Client-Type";

    public static ClientContext From(HttpContext http)
    {
        var declared = http.Request.Headers[ClientTypeHeader].ToString();
        var clientType = Enum.TryParse<ClientType>(declared, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : ClientType.Api;

        return new ClientContext(
            clientType,
            http.Connection.RemoteIpAddress?.ToString(),
            http.Request.Headers.UserAgent.ToString() is { Length: > 0 } userAgent ? userAgent : null);
    }
}
