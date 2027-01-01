using Crm.Identity.Application.Abstractions;
using Crm.Identity.Application.Authentication;
using Crm.Identity.Contracts.Account;
using Crm.Identity.Contracts.Auth;
using Crm.Identity.Domain.Events;
using Crm.Identity.Domain.Sessions;
using Crm.Identity.Domain.Users;
using Crm.SharedKernel.Results;
using Crm.SharedKernel.Security;
using Microsoft.AspNetCore.Identity;

namespace Crm.Identity.Application.Account;

/// <summary>What a signed-in user can see and change about their own account.</summary>
public sealed class AccountService(
    UserManager<User> users,
    IRoleRepository roles,
    IPermissionService permissions,
    AuthenticatorEnrollment enrollment,
    SessionService sessions,
    TrustedDeviceService trustedDevices,
    ISecurityEventLog events,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<ProfileResponse>> GetProfileAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var roleNames = await users.GetRolesAsync(user);
        var granted = await permissions.GetPermissionsAsync([.. roleNames], cancellationToken);
        return new ProfileResponse(
            user.Id,
            user.Email!,
            user.FullName,
            user.UserType.ToString(),
            [.. roleNames.Order()],
            granted.ToDictionary(p => p.Key, p => p.Value.ToString()),
            user.TwoFactorEnabled,
            await RoleRequiresMfaAsync(roleNames, cancellationToken),
            user.TwoFactorEnabled ? await users.CountRecoveryCodesAsync(user) : 0,
            user.PasswordChangedAt);
    }

    public async Task<Result<MfaSetupResponse>> StartMfaSetupAsync(Guid userId)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        return user.TwoFactorEnabled ? IdentityErrors.MfaAlreadyEnabled : await enrollment.GetSetupAsync(user);
    }

    public async Task<Result<RecoveryCodesResponse>> EnableMfaAsync(
        Guid userId, EnableMfaRequest request, ClientContext client, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        if (user.TwoFactorEnabled)
        {
            return IdentityErrors.MfaAlreadyEnabled;
        }

        var recoveryCodes = await enrollment.ConfirmAsync(user, request.Code);
        if (recoveryCodes.IsFailure)
        {
            return recoveryCodes.Error;
        }

        events.Record(SecurityEventType.MfaEnabled, user.Id, client);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new RecoveryCodesResponse(recoveryCodes.Value);
    }

    /// <summary>Turns two-factor off. Refused when one of the user's roles makes it mandatory.</summary>
    public async Task<Result> DisableMfaAsync(
        Guid userId,
        Guid? currentSessionId,
        ConfirmPasswordRequest request,
        ClientContext client,
        CancellationToken cancellationToken)
    {
        var confirmed = await ConfirmPasswordAsync(userId, request.Password);
        if (confirmed.IsFailure)
        {
            return confirmed.Error;
        }

        var user = confirmed.Value;
        if (!user.TwoFactorEnabled)
        {
            return IdentityErrors.MfaNotEnabled;
        }

        if (await RoleRequiresMfaAsync(await users.GetRolesAsync(user), cancellationToken))
        {
            return IdentityErrors.MfaRequiredByRole;
        }

        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        await trustedDevices.RevokeAllAsync(user.Id, cancellationToken);
        await sessions.RevokeAllAsync(user.Id, SessionRevocationReasons.MfaChanged, currentSessionId, cancellationToken);
        events.Record(SecurityEventType.MfaDisabled, user.Id, client);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>Replaces the recovery codes. The old ones stop working.</summary>
    public async Task<Result<RecoveryCodesResponse>> RegenerateRecoveryCodesAsync(
        Guid userId, ConfirmPasswordRequest request, ClientContext client, CancellationToken cancellationToken)
    {
        var confirmed = await ConfirmPasswordAsync(userId, request.Password);
        if (confirmed.IsFailure)
        {
            return confirmed.Error;
        }

        if (!confirmed.Value.TwoFactorEnabled)
        {
            return IdentityErrors.MfaNotEnabled;
        }

        var codes = await enrollment.GenerateRecoveryCodesAsync(confirmed.Value);
        events.Record(SecurityEventType.RecoveryCodesRegenerated, userId, client);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new RecoveryCodesResponse(codes);
    }

    private async Task<Result<User>> ConfirmPasswordAsync(Guid userId, string password)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        return await users.CheckPasswordAsync(user, password) ? user : IdentityErrors.WrongPassword;
    }

    private async Task<bool> RoleRequiresMfaAsync(IList<string> roleNames, CancellationToken cancellationToken)
    {
        var held = await roles.FindByNamesAsync([.. roleNames], cancellationToken);
        return held.Any(r => r.RequiresMfa);
    }
}
