using Crm.Identity.Application;
using Crm.Identity.Application.Account;
using Crm.Identity.Application.Authentication;
using Crm.Identity.Contracts.Account;
using Crm.SharedKernel.Security;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Crm.Identity.Endpoints;

/// <summary>What any signed-in user can do with their own account.</summary>
internal static class AccountEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        var me = api.MapGroup("/me").WithTags("My account").RequireAuthorization();

        me.MapGet("/", async (AccountService account, ICurrentUser user, CancellationToken ct) =>
                (await account.GetProfileAsync(user.UserId!.Value, ct)).ToHttp())
            .WithSummary("Profile, roles and permissions of the signed-in user.");

        me.MapPost("/password", async (ChangePasswordRequest request, PasswordService passwords, ICurrentUser user, HttpContext http, CancellationToken ct) =>
                (await passwords.ChangeAsync(user.UserId!.Value, user.SessionId, request, ClientContextFactory.From(http), ct)).ToHttp())
            .Validate<ChangePasswordRequest>()
            .WithSummary("Change password. Other sessions end and remembered devices are forgotten.");

        me.MapPost("/mfa/setup", async (AccountService account, ICurrentUser user) =>
                (await account.StartMfaSetupAsync(user.UserId!.Value)).ToHttp())
            .WithSummary("Get the authenticator key to turn two-factor on.");

        me.MapPost("/mfa/enable", async (EnableMfaRequest request, AccountService account, ICurrentUser user, HttpContext http, CancellationToken ct) =>
                (await account.EnableMfaAsync(user.UserId!.Value, request, ClientContextFactory.From(http), ct)).ToHttp())
            .Validate<EnableMfaRequest>()
            .WithSummary("Turn two-factor on. Returns recovery codes once.");

        me.MapPost("/mfa/disable", async (ConfirmPasswordRequest request, AccountService account, ICurrentUser user, HttpContext http, CancellationToken ct) =>
                (await account.DisableMfaAsync(user.UserId!.Value, user.SessionId, request, ClientContextFactory.From(http), ct)).ToHttp())
            .Validate<ConfirmPasswordRequest>()
            .WithSummary("Turn two-factor off, unless a role requires it.");

        me.MapPost("/mfa/recovery-codes", async (ConfirmPasswordRequest request, AccountService account, ICurrentUser user, HttpContext http, CancellationToken ct) =>
                (await account.RegenerateRecoveryCodesAsync(user.UserId!.Value, request, ClientContextFactory.From(http), ct)).ToHttp())
            .Validate<ConfirmPasswordRequest>()
            .WithSummary("Replace the recovery codes.");

        me.MapGet("/trusted-devices", async (TrustedDeviceService devices, ICurrentUser user, CancellationToken ct) =>
                Results.Ok(await devices.ListAsync(user.UserId!.Value, ct)))
            .WithSummary("Devices that skip the two-factor step.");

        me.MapDelete("/trusted-devices/{deviceId:guid}", async (Guid deviceId, TrustedDeviceService devices, ICurrentUser user, HttpContext http, CancellationToken ct) =>
                (await devices.RevokeAsync(user.UserId!.Value, deviceId, ClientContextFactory.From(http), ct)).ToHttp())
            .WithSummary("Stop trusting a device.");

        me.MapGet("/sessions", async (SessionService sessions, ICurrentUser user, CancellationToken ct) =>
                Results.Ok(await sessions.ListAsync(user.UserId!.Value, user.SessionId, ct)))
            .WithSummary("Where the account is signed in.");

        me.MapDelete("/sessions/{sessionId:guid}", async (Guid sessionId, SessionService sessions, ICurrentUser user, HttpContext http, CancellationToken ct) =>
                (await sessions.RevokeAsync(user.UserId!.Value, sessionId, ClientContextFactory.From(http), ct)).ToHttp())
            .WithSummary("Sign out one session.");
    }
}
