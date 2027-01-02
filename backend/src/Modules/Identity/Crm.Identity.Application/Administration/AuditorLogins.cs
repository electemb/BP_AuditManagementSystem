using Crm.Identity.Application.Abstractions;
using Crm.Identity.Application.Authentication;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Directory;
using Crm.Identity.Domain.Events;
using Crm.Identity.Domain.Sessions;
using Crm.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace Crm.Identity.Application.Administration;

/// <summary>Keeps the sign-in account of an auditor in step with the auditor pool.</summary>
public sealed class AuditorLogins(
    UserManager<User> users,
    SessionService sessions,
    TrustedDeviceService trustedDevices,
    ISecurityEventLog events,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IAuditorLogins
{
    public async Task<bool> EmailTakenAsync(string email, Guid? exceptUserId, CancellationToken cancellationToken) =>
        await users.FindByEmailAsync(email.Trim()) is { } user && user.Id != exceptUserId;

    public async Task<Guid?> CreateAsync(AuditorLogin login, Guid actorId, CancellationToken cancellationToken)
    {
        if (await EmailTakenAsync(login.Email, null, cancellationToken))
        {
            return null;
        }

        var user = User.Invite(login.Email, login.FullName, TypeOf(login), clock.GetUtcNow());
        if (!(await users.CreateAsync(user)).Succeeded)
        {
            return null;
        }

        await users.AddToRoleAsync(user, RoleOf(login));
        events.Record(SecurityEventType.UserInvited, user.Id, actorId: actorId, detail: RoleOf(login));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return user.Id;
    }

    public async Task UpdateAsync(Guid userId, AuditorLogin login, Guid actorId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return;
        }

        var email = login.Email.Trim().ToLowerInvariant();
        if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
        {
            await users.SetEmailAsync(user, email);
            await users.SetUserNameAsync(user, email);
        }

        user.Rename(login.FullName);
        if (user.UserType != TypeOf(login))
        {
            user.ChangeType(TypeOf(login));
            await users.RemoveFromRolesAsync(user, await users.GetRolesAsync(user));
            await users.AddToRoleAsync(user, RoleOf(login));

            // Access tokens carry role names, so end the sessions to apply the change at once.
            await sessions.RevokeAllAsync(user.Id, SessionRevocationReasons.RevokedByAdmin, null, cancellationToken);
            events.Record(SecurityEventType.UserRolesChanged, user.Id, actorId: actorId, detail: RoleOf(login));
        }

        await users.UpdateAsync(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task EndAsync(Guid userId, Guid actorId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || user.Status == UserStatus.Deactivated)
        {
            return;
        }

        var before = user.Status;
        user.Deactivate();
        await users.UpdateAsync(user);
        await sessions.RevokeAllAsync(user.Id, SessionRevocationReasons.AccountDisabled, null, cancellationToken);
        await trustedDevices.RevokeAllAsync(user.Id, cancellationToken);
        events.Record(SecurityEventType.UserStatusChanged, user.Id, actorId: actorId, detail: $"{before} to {user.Status}");
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static UserType TypeOf(AuditorLogin login) => login.External ? UserType.Auditor : UserType.Employee;

    private static string RoleOf(AuditorLogin login) => login.External ? RoleNames.ExternalAuditor : RoleNames.InternalAuditor;
}
