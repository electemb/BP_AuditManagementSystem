using Crm.Identity.Application.Abstractions;
using Crm.Identity.Contracts.Auth;
using Crm.Identity.Domain.Events;
using Crm.Identity.Domain.Users;
using Crm.SharedKernel.Results;
using Microsoft.AspNetCore.Identity;

namespace Crm.Identity.Application.Authentication;

/// <summary>
/// The sign-in flow: password first, then two-factor when the account or one of its roles
/// requires it, unless the device is remembered.
/// </summary>
public sealed class SignInService(
    UserManager<User> users,
    IRoleRepository roles,
    ISecurityPolicyRepository policies,
    SessionService sessions,
    TrustedDeviceService trustedDevices,
    AuthenticatorEnrollment enrollment,
    ITokenService tokens,
    ISecurityEventLog events,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<Result<AuthResponse>> SignInAsync(
        LoginRequest request, ClientContext client, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.CanSignIn)
        {
            // Spend the same time as a real password check so timing does not reveal the account.
            users.PasswordHasher.HashPassword(user!, request.Password);
            return await FailAsync(
                SecurityEventType.SignInFailed, user?.Id, client, IdentityErrors.InvalidCredentials, cancellationToken,
                email: request.Email);
        }

        if (await users.IsLockedOutAsync(user))
        {
            return IdentityErrors.LockedOut;
        }

        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            return await RejectAttemptAsync(
                user, SecurityEventType.SignInFailed, client, IdentityErrors.InvalidCredentials, cancellationToken);
        }

        var roleNames = await users.GetRolesAsync(user);
        if (!await RequiresMfaAsync(user, roleNames, cancellationToken))
        {
            return await CompleteAsync(user, roleNames, client, [AuthMethods.Password], cancellationToken);
        }

        if (!user.TwoFactorEnabled)
        {
            return await ChallengeAsync(user, MfaChallengePurpose.Enroll, cancellationToken);
        }

        if (await trustedDevices.TryUseAsync(user.Id, request.TrustedDeviceToken, client, cancellationToken))
        {
            return await CompleteAsync(
                user, roleNames, client, [AuthMethods.Password, AuthMethods.TrustedDevice], cancellationToken);
        }

        return await ChallengeAsync(user, MfaChallengePurpose.Verify, cancellationToken);
    }

    public async Task<Result<AuthResponse>> VerifyMfaAsync(
        VerifyMfaRequest request, ClientContext client, CancellationToken cancellationToken)
    {
        var challenged = await FindChallengedUserAsync(request.ChallengeToken, MfaChallengePurpose.Verify);
        if (challenged.IsFailure)
        {
            return challenged.Error;
        }

        var user = challenged.Value;
        if (!await enrollment.VerifyCodeAsync(user, request.Code))
        {
            return await RejectAttemptAsync(
                user, SecurityEventType.MfaChallengeFailed, client, IdentityErrors.InvalidMfaCode, cancellationToken);
        }

        var grant = request.RememberDevice
            ? await trustedDevices.RememberAsync(user.Id, client, request.DeviceName, cancellationToken)
            : null;

        return await CompleteAsync(
            user, await users.GetRolesAsync(user), client, [AuthMethods.Password, AuthMethods.Otp], cancellationToken,
            grant);
    }

    /// <summary>Signs in with a one-time recovery code when the authenticator is unavailable. Never remembers the device.</summary>
    public async Task<Result<AuthResponse>> RedeemRecoveryCodeAsync(
        RecoveryCodeRequest request, ClientContext client, CancellationToken cancellationToken)
    {
        var challenged = await FindChallengedUserAsync(request.ChallengeToken, MfaChallengePurpose.Verify);
        if (challenged.IsFailure)
        {
            return challenged.Error;
        }

        var user = challenged.Value;
        var redeemed = await users.RedeemTwoFactorRecoveryCodeAsync(user, request.RecoveryCode.Trim());
        if (!redeemed.Succeeded)
        {
            return await RejectAttemptAsync(
                user, SecurityEventType.MfaChallengeFailed, client, IdentityErrors.InvalidRecoveryCode,
                cancellationToken);
        }

        events.Record(SecurityEventType.RecoveryCodeUsed, user.Id, client);
        return await CompleteAsync(
            user, await users.GetRolesAsync(user), client, [AuthMethods.Password, AuthMethods.RecoveryCode],
            cancellationToken);
    }

    public async Task<Result<MfaSetupResponse>> StartEnrollmentAsync(StartMfaEnrollmentRequest request)
    {
        var challenged = await FindChallengedUserAsync(request.ChallengeToken, MfaChallengePurpose.Enroll);
        if (challenged.IsFailure)
        {
            return challenged.Error;
        }

        return challenged.Value.TwoFactorEnabled
            ? IdentityErrors.MfaAlreadyEnabled
            : await enrollment.GetSetupAsync(challenged.Value);
    }

    public async Task<Result<AuthResponse>> ConfirmEnrollmentAsync(
        ConfirmMfaEnrollmentRequest request, ClientContext client, CancellationToken cancellationToken)
    {
        var challenged = await FindChallengedUserAsync(request.ChallengeToken, MfaChallengePurpose.Enroll);
        if (challenged.IsFailure)
        {
            return challenged.Error;
        }

        var user = challenged.Value;
        if (user.TwoFactorEnabled)
        {
            return IdentityErrors.MfaAlreadyEnabled;
        }

        var recoveryCodes = await enrollment.ConfirmAsync(user, request.Code);
        if (recoveryCodes.IsFailure)
        {
            return await RejectAttemptAsync(
                user, SecurityEventType.MfaChallengeFailed, client, recoveryCodes.Error, cancellationToken);
        }

        events.Record(SecurityEventType.MfaEnabled, user.Id, client);
        var grant = request.RememberDevice
            ? await trustedDevices.RememberAsync(user.Id, client, request.DeviceName, cancellationToken)
            : null;

        return await CompleteAsync(
            user, await users.GetRolesAsync(user), client, [AuthMethods.Password, AuthMethods.Otp], cancellationToken,
            grant, recoveryCodes.Value);
    }

    private async Task<bool> RequiresMfaAsync(User user, IList<string> roleNames, CancellationToken cancellationToken)
    {
        if (user.TwoFactorEnabled)
        {
            return true;
        }

        var held = await roles.FindByNamesAsync([.. roleNames], cancellationToken);
        return held.Any(r => r.RequiresMfa);
    }

    private async Task<Result<User>> FindChallengedUserAsync(string challengeToken, MfaChallengePurpose purpose)
    {
        if (await tokens.ValidateMfaChallengeAsync(challengeToken, purpose) is not { } userId)
        {
            return IdentityErrors.ChallengeExpired;
        }

        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || !user.CanSignIn)
        {
            return IdentityErrors.ChallengeExpired;
        }

        return await users.IsLockedOutAsync(user) ? IdentityErrors.LockedOut : user;
    }

    private async Task<Result<AuthResponse>> ChallengeAsync(
        User user, MfaChallengePurpose purpose, CancellationToken cancellationToken)
    {
        var policy = await policies.GetAsync(cancellationToken);
        var challenge = tokens.CreateMfaChallenge(user.Id, purpose);
        return new AuthResponse(
            purpose == MfaChallengePurpose.Enroll ? AuthStatus.MfaEnrollmentRequired : AuthStatus.MfaRequired,
            Mfa: new MfaChallenge(challenge.Value, challenge.ExpiresAt, policy.MfaRememberDeviceDays));
    }

    private async Task<Result<AuthResponse>> CompleteAsync(
        User user,
        IList<string> roleNames,
        ClientContext client,
        string[] authenticationMethods,
        CancellationToken cancellationToken,
        TrustedDeviceGrant? trustedDevice = null,
        IReadOnlyList<string>? recoveryCodes = null)
    {
        user.RecordSignIn(clock.GetUtcNow());
        await users.ResetAccessFailedCountAsync(user);

        var tokenPair = await sessions.StartAsync(user, roleNames, client, authenticationMethods, cancellationToken);
        events.Record(
            SecurityEventType.SignInSucceeded, user.Id, client, detail: string.Join(' ', authenticationMethods));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new AuthResponse(AuthStatus.Authenticated, tokenPair, TrustedDevice: trustedDevice, RecoveryCodes: recoveryCodes);
    }

    /// <summary>Counts a wrong password or code towards lockout, then fails.</summary>
    private async Task<Result<AuthResponse>> RejectAttemptAsync(
        User user, SecurityEventType type, ClientContext client, Error error, CancellationToken cancellationToken)
    {
        await users.AccessFailedAsync(user);
        if (await users.IsLockedOutAsync(user))
        {
            events.Record(SecurityEventType.AccountLockedOut, user.Id, client);
        }

        return await FailAsync(type, user.Id, client, error, cancellationToken);
    }

    private async Task<Result<AuthResponse>> FailAsync(
        SecurityEventType type,
        Guid? userId,
        ClientContext client,
        Error error,
        CancellationToken cancellationToken,
        string? email = null)
    {
        events.Record(type, userId, client, email);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return error;
    }
}

/// <summary>Values of the "amr" claim: how the user proved who they are.</summary>
public static class AuthMethods
{
    public const string Password = "pwd";
    public const string Otp = "otp";
    public const string RecoveryCode = "recovery";
    public const string TrustedDevice = "trusted_device";
}
