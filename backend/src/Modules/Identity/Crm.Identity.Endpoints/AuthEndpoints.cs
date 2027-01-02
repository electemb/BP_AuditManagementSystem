using Crm.Identity.Application.Account;
using Crm.Identity.Application.Authentication;
using Crm.Identity.Contracts.Auth;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Crm.Identity.Endpoints;

/// <summary>Anonymous endpoints that turn credentials into a session. All are rate limited.</summary>
internal static class AuthEndpoints
{
    public static void Map(IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/auth")
            .WithTags("Authentication")
            .AllowAnonymous()
            .RequireRateLimiting(IdentityEndpoints.AuthRateLimitPolicy);

        auth.MapPost("/login", async (LoginRequest request, SignInService signIn, HttpContext http, CancellationToken ct) =>
                (await signIn.SignInAsync(request, ClientContextFactory.From(http), ct)).ToHttp())
            .Validate<LoginRequest>()
            .WithSummary("Sign in with email and password. May answer with a two-factor challenge.");

        auth.MapPost("/mfa/verify", async (VerifyMfaRequest request, SignInService signIn, HttpContext http, CancellationToken ct) =>
                (await signIn.VerifyMfaAsync(request, ClientContextFactory.From(http), ct)).ToHttp())
            .Validate<VerifyMfaRequest>()
            .WithSummary("Complete sign-in with an authenticator code, optionally remembering the device.");

        auth.MapPost("/mfa/recovery", async (RecoveryCodeRequest request, SignInService signIn, HttpContext http, CancellationToken ct) =>
                (await signIn.RedeemRecoveryCodeAsync(request, ClientContextFactory.From(http), ct)).ToHttp())
            .Validate<RecoveryCodeRequest>()
            .WithSummary("Complete sign-in with a one-time recovery code.");

        auth.MapPost("/mfa/enrollment/start", async (StartMfaEnrollmentRequest request, SignInService signIn) =>
                (await signIn.StartEnrollmentAsync(request)).ToHttp())
            .Validate<StartMfaEnrollmentRequest>()
            .WithSummary("Get the authenticator key when the role requires two-factor and it is not yet set up.");

        auth.MapPost("/mfa/enrollment/confirm", async (ConfirmMfaEnrollmentRequest request, SignInService signIn, HttpContext http, CancellationToken ct) =>
                (await signIn.ConfirmEnrollmentAsync(request, ClientContextFactory.From(http), ct)).ToHttp())
            .Validate<ConfirmMfaEnrollmentRequest>()
            .WithSummary("Confirm the authenticator and complete sign-in. Returns recovery codes once.");

        auth.MapPost("/refresh", async (RefreshRequest request, SessionService sessions, HttpContext http, CancellationToken ct) =>
                (await sessions.RefreshAsync(request.RefreshToken, ClientContextFactory.From(http), ct)).ToHttp())
            .Validate<RefreshRequest>()
            .WithSummary("Exchange a refresh token for new tokens. Each refresh token works once.");

        auth.MapPost("/logout", async (LogoutRequest request, SessionService sessions, HttpContext http, CancellationToken ct) =>
            {
                await sessions.SignOutAsync(request.RefreshToken, ClientContextFactory.From(http), ct);
                return Results.NoContent();
            })
            .Validate<LogoutRequest>()
            .WithSummary("End the session the refresh token belongs to.");

        auth.MapPost("/password/forgot", async (ForgotPasswordRequest request, PasswordService passwords, HttpContext http, CancellationToken ct) =>
            {
                await passwords.RequestResetAsync(request, ClientContextFactory.From(http), ct);
                return Results.Accepted();
            })
            .Validate<ForgotPasswordRequest>()
            .WithSummary("Email a password-reset link. Always answers 202, whether or not the account exists.");

        auth.MapPost("/password/reset", async (ResetPasswordRequest request, PasswordService passwords, HttpContext http, CancellationToken ct) =>
                (await passwords.ResetAsync(request, ClientContextFactory.From(http), ct)).ToHttp())
            .Validate<ResetPasswordRequest>()
            .WithSummary("Set a password from an invitation or reset link.");
    }
}
