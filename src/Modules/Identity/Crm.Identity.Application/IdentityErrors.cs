using Crm.SharedKernel.Results;
using Microsoft.AspNetCore.Identity;

namespace Crm.Identity.Application;

/// <summary>Every expected failure of the identity module, in one place.</summary>
public static class IdentityErrors
{
    // Deliberately the same for an unknown email, a wrong password and a disabled account,
    // so that the response does not reveal which accounts exist.
    public static readonly Error InvalidCredentials =
        Error.Unauthorized("auth.invalid_credentials", "The email or password is incorrect.");

    public static readonly Error LockedOut =
        Error.TooManyRequests("auth.locked_out", "Too many failed attempts. Wait 15 minutes, then try again.");

    public static readonly Error ChallengeExpired =
        Error.Unauthorized("auth.challenge_expired", "This sign-in attempt has expired. Sign in again.");

    public static readonly Error InvalidMfaCode =
        Error.Validation("auth.invalid_code", "That code is not correct. Enter the current code from your authenticator app.");

    public static readonly Error InvalidRecoveryCode =
        Error.Validation("auth.invalid_recovery_code", "That recovery code is not valid or has already been used.");

    public static readonly Error InvalidRefreshToken =
        Error.Unauthorized("auth.invalid_refresh_token", "Your session has ended. Sign in again.");

    public static readonly Error InvalidResetToken =
        Error.Validation("auth.invalid_reset_token", "This link has expired or has already been used. Ask for a new one.");

    public static readonly Error WrongPassword =
        Error.Validation("account.wrong_password", "The current password is incorrect.");

    public static readonly Error MfaAlreadyEnabled =
        Error.Conflict("mfa.already_enabled", "Two-factor authentication is already set up for this account.");

    public static readonly Error MfaNotEnabled =
        Error.Conflict("mfa.not_enabled", "Two-factor authentication is not set up for this account.");

    public static readonly Error MfaRequiredByRole =
        Error.Conflict("mfa.required_by_role", "Your role requires two-factor authentication, so it cannot be turned off.");

    public static readonly Error UserNotFound = Error.NotFound("users.not_found", "That user does not exist.");

    public static readonly Error EmailTaken =
        Error.Conflict("users.email_taken", "A user with this email address already exists.");

    public static readonly Error CannotChangeOwnAccess =
        Error.Conflict("users.cannot_change_self", "You cannot change your own roles or status. Ask another administrator.");

    public static readonly Error NotInvited =
        Error.Conflict("users.not_invited", "This user has already set a password.");

    public static readonly Error DeviceNotFound = Error.NotFound("devices.not_found", "That device is no longer trusted.");

    public static readonly Error SessionNotFound = Error.NotFound("sessions.not_found", "That session has already ended.");

    public static Error UnknownUserType(string value) =>
        Error.Validation("users.unknown_type", $"\"{value}\" is not a user type. Use Employee, Auditor or Customer.");

    public static Error UnknownRoles(IEnumerable<string> names) =>
        Error.Validation("users.unknown_roles", $"These roles do not exist: {string.Join(", ", names)}.");

    public static Error RolesNotAssignable(IEnumerable<string> names, string userType) =>
        Error.Validation(
            "users.roles_not_assignable",
            $"These roles cannot be given to a user of type {userType}: {string.Join(", ", names)}.");

    /// <summary>Turns a failed ASP.NET Core Identity result into a validation error the client can show.</summary>
    public static Error FromIdentity(IdentityResult result, string field, string fallbackCode = "identity.rejected")
    {
        var messages = result.Errors.Select(e => e.Description).ToArray();
        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken)))
        {
            return InvalidResetToken;
        }

        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
        {
            return WrongPassword;
        }

        return Error.Validation(
            fallbackCode,
            messages.Length > 0 ? string.Join(" ", messages) : "The request could not be completed.",
            new Dictionary<string, string[]> { [field] = messages });
    }
}
