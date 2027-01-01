using Microsoft.AspNetCore.Identity;

namespace Crm.Identity.Domain.Users;

/// <summary>Who the account belongs to. Decides which roles it may hold.</summary>
public enum UserType
{
    /// <summary>Internal staff of the consultancy, including internal auditors.</summary>
    Employee = 1,

    /// <summary>An external auditor: a freelancer or one supplied by an audit firm.</summary>
    Auditor = 2,

    /// <summary>A person at a client company, facility or paying party.</summary>
    Customer = 3,
}

public enum UserStatus
{
    /// <summary>Created by an administrator; has not yet set a password.</summary>
    Invited = 1,
    Active = 2,

    /// <summary>Temporarily blocked. Can be reinstated.</summary>
    Suspended = 3,

    /// <summary>Engagement ended. History is kept; access is gone (FR-ADR-07).</summary>
    Deactivated = 4,
}

/// <summary>
/// An account that can sign in. Credentials, lockout and the authenticator key are handled by
/// ASP.NET Core Identity; this class adds what the consultancy needs to know about the person.
/// </summary>
public sealed class User : IdentityUser<Guid>
{
    public const int FullNameMaxLength = 200;

    private User()
    {
    }

    public string FullName { get; private set; } = string.Empty;

    public UserType UserType { get; private set; }

    public UserStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? LastSignInAt { get; private set; }

    public DateTimeOffset? PasswordChangedAt { get; private set; }

    public bool CanSignIn => Status == UserStatus.Active;

    public static User Invite(string email, string fullName, UserType userType, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);

        var normalisedEmail = email.Trim().ToLowerInvariant();
        return new User
        {
            Id = Guid.CreateVersion7(now),
            UserName = normalisedEmail,
            Email = normalisedEmail,
            FullName = fullName.Trim(),
            UserType = userType,
            Status = UserStatus.Invited,
            CreatedAt = now,
        };
    }

    /// <summary>Called when the person sets their first password from the invitation link.</summary>
    public void AcceptInvitation()
    {
        if (Status == UserStatus.Invited)
        {
            Status = UserStatus.Active;
            EmailConfirmed = true;
        }
    }

    public void Suspend()
    {
        if (Status is UserStatus.Active or UserStatus.Invited)
        {
            Status = UserStatus.Suspended;
        }
    }

    public void Reinstate()
    {
        if (Status == UserStatus.Suspended)
        {
            Status = PasswordHash is null ? UserStatus.Invited : UserStatus.Active;
        }
    }

    public void Deactivate() => Status = UserStatus.Deactivated;

    public void Rename(string fullName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        FullName = fullName.Trim();
    }

    /// <summary>Follows a move between the payroll and an outside engagement. The roles change with it.</summary>
    public void ChangeType(UserType userType) => UserType = userType;

    public void RecordSignIn(DateTimeOffset now) => LastSignInAt = now;

    public void RecordPasswordChange(DateTimeOffset now) => PasswordChangedAt = now;
}
