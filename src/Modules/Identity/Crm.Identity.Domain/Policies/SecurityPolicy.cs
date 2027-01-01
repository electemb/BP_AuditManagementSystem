using Crm.SharedKernel.Results;

namespace Crm.Identity.Domain.Policies;

/// <summary>
/// Sign-in rules an administrator can change at run time. There is exactly one row.
/// </summary>
public sealed class SecurityPolicy
{
    public const int SingletonId = 1;
    public const int MaxRememberDeviceDays = 90;
    public const int MinIdleTimeoutMinutes = 5;
    public const int MaxIdleTimeoutMinutes = 240;
    public const int MinSessionLifetimeHours = 1;
    public const int MaxSessionLifetimeHours = 24;

    private SecurityPolicy()
    {
    }

    public int Id { get; private set; } = SingletonId;

    /// <summary>
    /// Days a device stays trusted after two-factor authentication. Zero turns the option off,
    /// so every sign-in asks for a code.
    /// </summary>
    public int MfaRememberDeviceDays { get; private set; }

    /// <summary>Minutes without activity before a session ends (NFR-SEC-03).</summary>
    public int SessionIdleTimeoutMinutes { get; private set; }

    /// <summary>Hours after which a session ends regardless of activity.</summary>
    public int SessionLifetimeHours { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool CanRememberDevices => MfaRememberDeviceDays > 0;

    public TimeSpan SessionIdleTimeout => TimeSpan.FromMinutes(SessionIdleTimeoutMinutes);

    public TimeSpan SessionLifetime => TimeSpan.FromHours(SessionLifetimeHours);

    public static Result<SecurityPolicy> Create(
        int mfaRememberDeviceDays, int sessionIdleTimeoutMinutes, int sessionLifetimeHours, DateTimeOffset now)
    {
        var policy = new SecurityPolicy();
        var result = policy.Update(mfaRememberDeviceDays, sessionIdleTimeoutMinutes, sessionLifetimeHours, null, now);
        return result.IsSuccess ? policy : result.Error;
    }

    public Result Update(
        int mfaRememberDeviceDays,
        int sessionIdleTimeoutMinutes,
        int sessionLifetimeHours,
        Guid? updatedBy,
        DateTimeOffset now)
    {
        var problems = new Dictionary<string, string[]>();

        if (mfaRememberDeviceDays is < 0 or > MaxRememberDeviceDays)
        {
            problems[nameof(MfaRememberDeviceDays)] =
                [$"Enter a number of days from 0 to {MaxRememberDeviceDays}. Use 0 to ask for a code at every sign-in."];
        }

        if (sessionIdleTimeoutMinutes is < MinIdleTimeoutMinutes or > MaxIdleTimeoutMinutes)
        {
            problems[nameof(SessionIdleTimeoutMinutes)] =
                [$"Enter a number of minutes from {MinIdleTimeoutMinutes} to {MaxIdleTimeoutMinutes}."];
        }

        if (sessionLifetimeHours is < MinSessionLifetimeHours or > MaxSessionLifetimeHours)
        {
            problems[nameof(SessionLifetimeHours)] =
                [$"Enter a number of hours from {MinSessionLifetimeHours} to {MaxSessionLifetimeHours}."];
        }

        if (problems.Count > 0)
        {
            return Error.Validation("security_policy.invalid", "Some settings are outside the allowed range.", problems);
        }

        MfaRememberDeviceDays = mfaRememberDeviceDays;
        SessionIdleTimeoutMinutes = sessionIdleTimeoutMinutes;
        SessionLifetimeHours = sessionLifetimeHours;
        UpdatedBy = updatedBy;
        UpdatedAt = now;
        return Result.Success();
    }
}
