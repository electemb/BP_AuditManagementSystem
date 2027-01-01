using Crm.Identity.Application.Abstractions;
using Crm.Identity.Application.Account;
using Crm.Identity.Application.Authentication;
using Crm.Identity.Contracts.Admin;
using Crm.Identity.Domain.Events;
using Crm.Identity.Domain.Sessions;
using Crm.Identity.Domain.Users;
using Crm.SharedKernel.Results;
using Microsoft.AspNetCore.Identity;

namespace Crm.Identity.Application.Administration;

/// <summary>User management for administrators: invite, roles, suspend, end access, reset two-factor.</summary>
public sealed class UserAdminService(
    UserManager<User> users,
    IUserDirectory directory,
    IRoleRepository roles,
    PasswordService passwords,
    SessionService sessions,
    TrustedDeviceService trustedDevices,
    IIdentityNotifier notifier,
    ISecurityEventLog events,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public const int MaxPageSize = 100;

    public async Task<PagedResponse<UserSummaryResponse>> ListAsync(
        string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var (items, total) = await directory.SearchAsync(search, page, pageSize, cancellationToken);
        return new PagedResponse<UserSummaryResponse>(
            [.. items.Select(i => ToSummary(i.User, i.Roles))], page, pageSize, total);
    }

    public async Task<Result<UserSummaryResponse>> InviteAsync(
        InviteUserRequest request, Guid actorId, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<UserType>(request.UserType, ignoreCase: true, out var userType)
            || !Enum.IsDefined(userType))
        {
            return IdentityErrors.UnknownUserType(request.UserType);
        }

        var roleCheck = await ValidateRolesAsync(request.Roles, userType, cancellationToken);
        if (roleCheck.IsFailure)
        {
            return roleCheck.Error;
        }

        if (await users.FindByEmailAsync(request.Email.Trim()) is not null)
        {
            return IdentityErrors.EmailTaken;
        }

        var user = User.Invite(request.Email, request.FullName, userType, clock.GetUtcNow());
        var created = await users.CreateAsync(user);
        if (!created.Succeeded)
        {
            return IdentityErrors.FromIdentity(created, nameof(request.Email));
        }

        await users.AddToRolesAsync(user, roleCheck.Value);
        await notifier.SendInvitationAsync(user, await passwords.CreateSetPasswordLinkAsync(user), cancellationToken);

        events.Record(
            SecurityEventType.UserInvited, user.Id, actorId: actorId, detail: string.Join(", ", roleCheck.Value));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToSummary(user, roleCheck.Value);
    }

    public async Task<Result> ResendInvitationAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        if (user.Status != UserStatus.Invited)
        {
            return IdentityErrors.NotInvited;
        }

        await notifier.SendInvitationAsync(user, await passwords.CreateSetPasswordLinkAsync(user), cancellationToken);
        return Result.Success();
    }

    public async Task<Result> SetRolesAsync(
        Guid userId, SetUserRolesRequest request, Guid actorId, CancellationToken cancellationToken)
    {
        var target = await FindOtherUserAsync(userId, actorId);
        if (target.IsFailure)
        {
            return target.Error;
        }

        var user = target.Value;
        var roleCheck = await ValidateRolesAsync(request.Roles, user.UserType, cancellationToken);
        if (roleCheck.IsFailure)
        {
            return roleCheck.Error;
        }

        var current = await users.GetRolesAsync(user);
        await users.RemoveFromRolesAsync(user, current.Except(roleCheck.Value));
        await users.AddToRolesAsync(user, roleCheck.Value.Except(current));

        // Access tokens carry role names, so end the sessions to apply the change at once.
        await sessions.RevokeAllAsync(user.Id, SessionRevocationReasons.RevokedByAdmin, null, cancellationToken);
        events.Record(
            SecurityEventType.UserRolesChanged, user.Id, actorId: actorId, detail: string.Join(", ", roleCheck.Value));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public Task<Result> SuspendAsync(Guid userId, Guid actorId, CancellationToken cancellationToken) =>
        ChangeStatusAsync(userId, actorId, user => user.Suspend(), endAccess: true, cancellationToken);

    public Task<Result> ReinstateAsync(Guid userId, Guid actorId, CancellationToken cancellationToken) =>
        ChangeStatusAsync(userId, actorId, user => user.Reinstate(), endAccess: false, cancellationToken);

    /// <summary>Ends the engagement: access stops at once and history is kept (FR-ADR-07).</summary>
    public Task<Result> DeactivateAsync(Guid userId, Guid actorId, CancellationToken cancellationToken) =>
        ChangeStatusAsync(userId, actorId, user => user.Deactivate(), endAccess: true, cancellationToken);

    /// <summary>
    /// For a user who lost their authenticator: removes it, so that the next sign-in sets up a
    /// new one when the role requires it.
    /// </summary>
    public async Task<Result> ResetMfaAsync(Guid userId, Guid actorId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        await trustedDevices.RevokeAllAsync(user.Id, cancellationToken);
        await sessions.RevokeAllAsync(user.Id, SessionRevocationReasons.MfaChanged, null, cancellationToken);
        events.Record(SecurityEventType.MfaReset, user.Id, actorId: actorId);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private async Task<Result> ChangeStatusAsync(
        Guid userId, Guid actorId, Action<User> change, bool endAccess, CancellationToken cancellationToken)
    {
        var target = await FindOtherUserAsync(userId, actorId);
        if (target.IsFailure)
        {
            return target.Error;
        }

        var user = target.Value;
        var before = user.Status;
        change(user);
        if (user.Status == before)
        {
            return Result.Success();
        }

        await users.UpdateAsync(user);
        if (endAccess)
        {
            await sessions.RevokeAllAsync(user.Id, SessionRevocationReasons.AccountDisabled, null, cancellationToken);
            await trustedDevices.RevokeAllAsync(user.Id, cancellationToken);
        }

        events.Record(
            SecurityEventType.UserStatusChanged, user.Id, actorId: actorId, detail: $"{before} to {user.Status}");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>Administrators may not change their own roles or status, so they cannot lock themselves out.</summary>
    private async Task<Result<User>> FindOtherUserAsync(Guid userId, Guid actorId)
    {
        if (userId == actorId)
        {
            return IdentityErrors.CannotChangeOwnAccess;
        }

        var user = await users.FindByIdAsync(userId.ToString());
        return user is null ? IdentityErrors.UserNotFound : user;
    }

    private async Task<Result<string[]>> ValidateRolesAsync(
        IReadOnlyList<string> requested, UserType userType, CancellationToken cancellationToken)
    {
        var names = requested.Select(r => r.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var found = await roles.FindByNamesAsync(names, cancellationToken);

        var unknown = names.Where(n => !found.Any(r => string.Equals(r.Name, n, StringComparison.OrdinalIgnoreCase)));
        if (unknown.Any())
        {
            return IdentityErrors.UnknownRoles(unknown);
        }

        var notAssignable = found.Where(r => r.AssignableTo != userType).Select(r => r.Name!).ToArray();
        if (notAssignable.Length > 0)
        {
            return IdentityErrors.RolesNotAssignable(notAssignable, userType.ToString());
        }

        return found.Select(r => r.Name!).ToArray();
    }

    private static UserSummaryResponse ToSummary(User user, IEnumerable<string> roleNames) => new(
        user.Id,
        user.Email!,
        user.FullName,
        user.UserType.ToString(),
        user.Status.ToString(),
        [.. roleNames.Order()],
        user.TwoFactorEnabled,
        user.CreatedAt,
        user.LastSignInAt);
}
