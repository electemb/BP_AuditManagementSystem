using System.Buffers.Text;
using System.Text;
using Crm.Identity.Application.Abstractions;
using Crm.Identity.Application.Authentication;
using Crm.Identity.Contracts.Account;
using Crm.Identity.Contracts.Auth;
using Crm.Identity.Domain.Events;
using Crm.Identity.Domain.Sessions;
using Crm.Identity.Domain.Users;
using Crm.SharedKernel.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Crm.Identity.Application.Account;

/// <summary>Setting, resetting and changing passwords.</summary>
public sealed class PasswordService(
    UserManager<User> users,
    SessionService sessions,
    TrustedDeviceService trustedDevices,
    IIdentityNotifier notifier,
    ISecurityEventLog events,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    IOptions<IdentityModuleOptions> options)
{
    /// <summary>
    /// Emails a link to set a new password. Always succeeds, so the response does not reveal
    /// whether the address belongs to an account.
    /// </summary>
    public async Task RequestResetAsync(
        ForgotPasswordRequest request, ClientContext client, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null || user.Status is not (UserStatus.Active or UserStatus.Invited))
        {
            return;
        }

        var link = await CreateSetPasswordLinkAsync(user);
        if (user.Status == UserStatus.Invited)
        {
            await notifier.SendInvitationAsync(user, link, cancellationToken);
        }
        else
        {
            await notifier.SendPasswordResetAsync(user, link, cancellationToken);
        }

        events.Record(SecurityEventType.PasswordResetRequested, user.Id, client);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Sets a password from an emailed link: a reset for an active user, or the first password
    /// for an invited one. Signs the user out everywhere and forgets remembered devices.
    /// </summary>
    public async Task<Result> ResetAsync(
        ResetPasswordRequest request, ClientContext client, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(request.UserId.ToString());
        if (user is null
            || user.Status is not (UserStatus.Active or UserStatus.Invited)
            || !TryDecodeToken(request.Token, out var token))
        {
            return IdentityErrors.InvalidResetToken;
        }

        var reset = await users.ResetPasswordAsync(user, token, request.NewPassword);
        if (!reset.Succeeded)
        {
            return IdentityErrors.FromIdentity(reset, nameof(request.NewPassword), "account.password_rejected");
        }

        user.AcceptInvitation();
        user.RecordPasswordChange(clock.GetUtcNow());
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);

        await sessions.RevokeAllAsync(user.Id, SessionRevocationReasons.PasswordChanged, null, cancellationToken);
        await trustedDevices.RevokeAllAsync(user.Id, cancellationToken);
        events.Record(SecurityEventType.PasswordReset, user.Id, client);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>Changes the password of a signed-in user. Other sessions end; the current one continues.</summary>
    public async Task<Result> ChangeAsync(
        Guid userId,
        Guid? currentSessionId,
        ChangePasswordRequest request,
        ClientContext client,
        CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var changed = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!changed.Succeeded)
        {
            return IdentityErrors.FromIdentity(changed, nameof(request.NewPassword), "account.password_rejected");
        }

        user.RecordPasswordChange(clock.GetUtcNow());
        await sessions.RevokeAllAsync(
            user.Id, SessionRevocationReasons.PasswordChanged, currentSessionId, cancellationToken);
        await trustedDevices.RevokeAllAsync(user.Id, cancellationToken);
        events.Record(SecurityEventType.PasswordChanged, user.Id, client);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>A single-use link to the web application's set-password page.</summary>
    public async Task<Uri> CreateSetPasswordLinkAsync(User user)
    {
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var encoded = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(token));
        return new Uri(options.Value.WebBaseUrl, $"/set-password?uid={user.Id}&token={encoded}");
    }

    private static bool TryDecodeToken(string encoded, out string token)
    {
        token = string.Empty;
        if (string.IsNullOrWhiteSpace(encoded) || !Base64Url.IsValid(encoded))
        {
            return false;
        }

        token = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(encoded));
        return true;
    }
}
