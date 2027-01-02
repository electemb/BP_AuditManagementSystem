using Crm.Administration.Contracts;
using Crm.Identity.Contracts.Directory;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;

namespace Crm.Administration.Application;

/// <summary>The audit log as people read it: every change with a name to it, and the sign-ins in between.</summary>
public sealed class AuditLogService(IAuditLogReader log, ISecurityLog security, IUserLookup users, AdministrationAccess access)
{
    public const int DefaultDays = 30;
    public const int MaxEntries = 2_000;

    private static readonly Dictionary<string, (string Action, string Detail)> SignInTexts = new()
    {
        ["SignInSucceeded"] = ("Sign-in", "Signed in."),
        ["SignInFailed"] = ("Sign-in", "Sign-in failed."),
        ["AccountLockedOut"] = ("Sign-in", "Account locked after too many failed attempts."),
        ["MfaChallengeFailed"] = ("Sign-in", "Wrong two-factor code."),
        ["MfaEnabled"] = ("Security", "Two-factor sign-in set up."),
        ["MfaDisabled"] = ("Security", "Two-factor sign-in turned off."),
        ["MfaReset"] = ("Security", "Two-factor sign-in reset."),
        ["RecoveryCodeUsed"] = ("Sign-in", "Signed in with a recovery code."),
        ["RecoveryCodesRegenerated"] = ("Security", "New recovery codes made."),
        ["DeviceTrusted"] = ("Security", "Device remembered."),
        ["DeviceRevoked"] = ("Security", "Remembered device removed."),
        ["SessionRevoked"] = ("Security", "Session ended."),
        ["RefreshTokenReuse"] = ("Security", "A used session key was sent again, so the session was ended."),
        ["PasswordChanged"] = ("Security", "Password changed."),
        ["PasswordResetRequested"] = ("Security", "Password reset asked for."),
        ["PasswordReset"] = ("Security", "Password reset."),
        ["UserInvited"] = ("Create", "User invited."),
        ["UserRolesChanged"] = ("Update", "Roles changed."),
        ["UserStatusChanged"] = ("Update", "Access changed."),
        ["SecurityPolicyChanged"] = ("Update", "Security policy changed."),
        ["SignedOut"] = ("Sign-in", "Signed out."),
    };

    public async Task<Result<AuditLogResponse>> ListAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var last = to ?? access.Today;
        var first = from ?? last.AddDays(1 - DefaultDays);
        if (first > last)
        {
            return AdministrationErrors.Field("audit_log.period", "to", "Choose an end date on or after the start date.");
        }

        var start = AdministrationAccess.StartOf(first);
        var end = AdministrationAccess.StartOf(last.AddDays(1));
        var changes = await log.ListAsync(start, end, MaxEntries + 1, cancellationToken);
        var signIns = await security.ListAsync(start, end, MaxEntries + 1, cancellationToken);

        var ids = changes.Select(c => c.ActorId).Concat(signIns.SelectMany(s => new[] { s.UserId, s.ActorId })).OfType<Guid>().Distinct().ToList();
        var names = await users.GetNamesAsync(ids, cancellationToken);
        var roles = await users.GetRolesAsync(ids, cancellationToken);
        string NameOf(Guid? id, string nobody) => id is { } known ? names.GetValueOrDefault(known, "User removed") : nobody;

        var items = changes
            .Select(c => new AuditLogItem(
                c.Id, c.Number, c.OccurredAt, NameOf(c.ActorId, c.IpAddress is null ? "System" : "Client link"), c.ActorId is { } actor ? roles.GetValueOrDefault(actor) : null,
                c.Action, c.EntityType, c.EntityName, c.Detail, c.Reason, c.IpAddress))
            .Concat(signIns.Select(s =>
            {
                var (action, text) = SignInTexts.GetValueOrDefault(s.Type, ("Security", s.Type));
                var who = s.ActorId ?? s.UserId;
                return new AuditLogItem(
                    s.Id, null, s.OccurredAt, NameOf(who, s.Email ?? "Unknown"), who is { } known ? roles.GetValueOrDefault(known) : null,
                    action, "Account", NameOf(s.UserId, s.Email ?? "Unknown"), WithDetail(text, s.Detail), null, s.IpAddress);
            }))
            .OrderByDescending(i => i.OccurredAt)
            .ToList();
        return new AuditLogResponse([.. items.Take(MaxEntries)], first, last, items.Count > MaxEntries);
    }

    /// <summary>The sign-in list keeps codes and session ids for the program. People read words.</summary>
    private static string WithDetail(string text, string? detail) => detail switch
    {
        null or "" => text,
        "pwd" => "Signed in with a password.",
        "pwd otp" => "Signed in with a password and a code.",
        "pwd recovery" => "Signed in with a password and a recovery code.",
        "pwd trusted_device" => "Signed in with a password, on a remembered device.",
        _ when detail.StartsWith("session ", StringComparison.Ordinal) => text,
        _ => $"{text} {detail}",
    };

    public async Task<AuditLogCheckResponse> CheckAsync(CancellationToken cancellationToken)
    {
        var result = await log.CheckAsync(cancellationToken);
        return new AuditLogCheckResponse(result.Entries, result.BrokenAt);
    }
}
