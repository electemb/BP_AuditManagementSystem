using Crm.Identity.Application.Authentication;
using Crm.Identity.Domain.Devices;
using Crm.Identity.Domain.Policies;
using Crm.Identity.Domain.Roles;
using Crm.Identity.Domain.Users;
using Crm.SharedKernel.Results;
using Crm.SharedKernel.Security;

namespace Crm.Identity.UnitTests;

public class TrustedDeviceTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 4, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_device_is_trusted_for_the_configured_number_of_days()
    {
        var device = TrustedDevice.Remember(Guid.NewGuid(), "hash", "Chrome on macOS", null, Now, rememberForDays: 14);

        Assert.True(device.IsValid(Now.AddDays(14).AddSeconds(-1)));
        Assert.False(device.IsValid(Now.AddDays(14)));
    }

    [Fact]
    public void A_revoked_device_is_no_longer_trusted()
    {
        var device = TrustedDevice.Remember(Guid.NewGuid(), "hash", null, null, Now, rememberForDays: 30);

        device.Revoke(Now.AddDays(1));

        Assert.False(device.IsValid(Now.AddDays(1)));
        Assert.Equal("Unknown device", device.Name);
    }

    [Fact]
    public void A_device_cannot_be_remembered_for_zero_days() =>
        Assert.Throws<ArgumentOutOfRangeException>(
            () => TrustedDevice.Remember(Guid.NewGuid(), "hash", null, null, Now, rememberForDays: 0));

    [Theory]
    [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 Chrome/131.0 Safari/537.36", "Chrome on macOS")]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0 Safari/537.36 Edg/131.0", "Edge on Windows")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Version/18.0 Mobile/15E148 Safari/604.1", "Safari on iPhone")]
    [InlineData("", "Unknown device")]
    public void A_user_agent_becomes_a_readable_device_name(string userAgent, string expected) =>
        Assert.Equal(expected, DeviceNames.FromUserAgent(userAgent));
}

public class SecurityPolicyTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 4, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Zero_days_turns_remember_device_off()
    {
        var policy = SecurityPolicy.Create(0, 30, 12, Now).Value;

        Assert.False(policy.CanRememberDevices);
    }

    [Theory]
    [InlineData(-1, 30, 12)]
    [InlineData(91, 30, 12)]
    [InlineData(30, 4, 12)]
    [InlineData(30, 30, 25)]
    public void Values_outside_the_allowed_range_are_rejected(int days, int idleMinutes, int lifetimeHours)
    {
        var result = SecurityPolicy.Create(days, idleMinutes, lifetimeHours, Now);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.NotEmpty(result.Error.Details!);
    }

    [Fact]
    public void A_rejected_update_leaves_the_policy_unchanged()
    {
        var policy = SecurityPolicy.Create(30, 30, 12, Now).Value;

        var result = policy.Update(500, 30, 12, Guid.NewGuid(), Now.AddDays(1));

        Assert.True(result.IsFailure);
        Assert.Equal(30, policy.MfaRememberDeviceDays);
        Assert.Equal(Now, policy.UpdatedAt);
    }
}

public class RoleAndUserTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 4, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Granting_a_permission_twice_changes_its_scope_instead_of_duplicating_it()
    {
        var role = Role.Create("Auditor", "Test", UserType.Auditor, requiresMfa: true, isSystem: false);

        role.Grant("offers.read", PermissionScope.Own);
        role.Grant("offers.read", PermissionScope.All);

        var permission = Assert.Single(role.Permissions);
        Assert.Equal(PermissionScope.All, permission.Scope);
    }

    [Fact]
    public void An_invited_user_cannot_sign_in_until_the_invitation_is_accepted()
    {
        var user = User.Invite(" New.User@Example.com ", "New User", UserType.Employee, Now);

        Assert.False(user.CanSignIn);
        Assert.Equal("new.user@example.com", user.Email);

        user.AcceptInvitation();

        Assert.True(user.CanSignIn);
        Assert.True(user.EmailConfirmed);
    }

    [Fact]
    public void A_deactivated_user_cannot_be_reinstated()
    {
        var user = User.Invite("a@example.com", "A", UserType.Auditor, Now);
        user.AcceptInvitation();

        user.Deactivate();
        user.Reinstate();

        Assert.Equal(UserStatus.Deactivated, user.Status);
        Assert.False(user.CanSignIn);
    }
}
