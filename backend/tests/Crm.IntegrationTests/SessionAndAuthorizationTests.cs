using System.Net;
using System.Net.Http.Json;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Account;
using Crm.Identity.Contracts.Admin;
using Crm.Identity.Contracts.Auth;
using static Crm.IntegrationTests.ApiClient;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class SessionAndAuthorizationTests(CrmApiFactory factory)
{
    [Fact]
    public async Task A_refresh_token_works_once_and_replaying_it_ends_the_session()
    {
        var user = await factory.CreateUserAsync(RoleNames.Sales);
        var client = factory.CreateClient();
        var auth = await (await client.LoginAsync(user.Email!)).ReadAsync<AuthResponse>();

        var refreshed = await (await client.PostAsJsonAsync($"{Api}/auth/refresh", new RefreshRequest(auth.Tokens!.RefreshToken)))
            .ReadAsync<TokenPair>();
        Assert.NotEqual(auth.Tokens.RefreshToken, refreshed.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().WithBearer(refreshed.AccessToken).GetAsync($"{Api}/me")).StatusCode);

        // The test host sets the reuse grace period to zero, so any replay counts as theft.
        var replay = await client.PostAsJsonAsync($"{Api}/auth/refresh", new RefreshRequest(auth.Tokens.RefreshToken));
        Assert.Equal("auth.invalid_refresh_token", await replay.ReadProblemCodeAsync(HttpStatusCode.Unauthorized));

        var afterReplay = await client.PostAsJsonAsync($"{Api}/auth/refresh", new RefreshRequest(refreshed.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, afterReplay.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().WithBearer(refreshed.AccessToken).GetAsync($"{Api}/me")).StatusCode);
    }

    [Fact]
    public async Task Signing_out_stops_the_access_token_at_once()
    {
        var user = await factory.CreateUserAsync(RoleNames.Sales);
        var client = factory.CreateClient();
        var auth = await (await client.LoginAsync(user.Email!)).ReadAsync<AuthResponse>();
        var authed = factory.CreateClient().WithBearer(auth.Tokens!.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await authed.GetAsync($"{Api}/me")).StatusCode);

        await client.PostAsJsonAsync($"{Api}/auth/logout", new LogoutRequest(auth.Tokens.RefreshToken));

        Assert.Equal(HttpStatusCode.Unauthorized, (await authed.GetAsync($"{Api}/me")).StatusCode);
    }

    [Fact]
    public async Task Endpoints_need_a_token_and_the_right_permission()
    {
        var sales = await factory.CreateUserAsync(RoleNames.Sales);
        var auth = await (await factory.CreateClient().LoginAsync(sales.Email!)).ReadAsync<AuthResponse>();

        var anonymous = await factory.CreateClient().GetAsync($"{Api}/admin/users");
        var withoutPermission = await factory.CreateClient().WithBearer(auth.Tokens!.AccessToken).GetAsync($"{Api}/admin/users");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, withoutPermission.StatusCode);
    }

    [Fact]
    public async Task Suspending_a_user_ends_their_access_at_once()
    {
        var admin = await factory.CreateUserAsync(RoleNames.Admin);
        var (adminAuth, _) = await factory.CreateClient().EnrollAndSignInAsync(admin.Email!);
        var adminClient = factory.CreateClient().WithBearer(adminAuth.Tokens!.AccessToken);

        var target = await factory.CreateUserAsync(RoleNames.Sales);
        var targetAuth = await (await factory.CreateClient().LoginAsync(target.Email!)).ReadAsync<AuthResponse>();
        var targetClient = factory.CreateClient().WithBearer(targetAuth.Tokens!.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await targetClient.GetAsync($"{Api}/me")).StatusCode);

        var suspended = await adminClient.PostAsync($"{Api}/admin/users/{target.Id}/suspend", null);
        Assert.Equal(HttpStatusCode.NoContent, suspended.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await targetClient.GetAsync($"{Api}/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().LoginAsync(target.Email!)).StatusCode);

        var self = await adminClient.PostAsync($"{Api}/admin/users/{admin.Id}/suspend", null);
        Assert.Equal("users.cannot_change_self", await self.ReadProblemCodeAsync(HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task The_remember_device_period_is_configurable_and_zero_turns_it_off()
    {
        var admin = await factory.CreateUserAsync(RoleNames.Admin);
        var (adminAuth, _) = await factory.CreateClient().EnrollAndSignInAsync(admin.Email!);
        var adminClient = factory.CreateClient().WithBearer(adminAuth.Tokens!.AccessToken);

        var user = await factory.CreateUserAsync(RoleNames.Operations);
        var client = factory.CreateClient();
        var (auth, sharedKey) = await client.EnrollAndSignInAsync(user.Email!, rememberDevice: true);

        try
        {
            var tooLong = await adminClient.PutAsJsonAsync($"{Api}/admin/security-policy", new UpdateSecurityPolicyRequest(365, 30, 12));
            Assert.Equal("security_policy.invalid", await tooLong.ReadProblemCodeAsync(HttpStatusCode.BadRequest));

            var updated = await (await adminClient.PutAsJsonAsync(
                $"{Api}/admin/security-policy", new UpdateSecurityPolicyRequest(7, 30, 12))).ReadAsync<SecurityPolicyResponse>();
            Assert.Equal(7, updated.MfaRememberDeviceDays);

            var challenge = await (await client.LoginAsync(user.Email!)).ReadAsync<AuthResponse>();
            var remembered = await (await client.PostAsJsonAsync(
                $"{Api}/auth/mfa/verify",
                new VerifyMfaRequest(challenge.Mfa!.ChallengeToken, Totp.Code(sharedKey), RememberDevice: true)))
                .ReadAsync<AuthResponse>();
            Assert.Equal(7, challenge.Mfa.RememberDeviceDays);
            Assert.InRange(remembered.TrustedDevice!.ExpiresAt, DateTimeOffset.UtcNow.AddDays(6), DateTimeOffset.UtcNow.AddDays(8));

            // The device remembered earlier under the 30-day policy is cut back to 7 days too.
            var listed = await (await factory.CreateClient().WithBearer(remembered.Tokens!.AccessToken)
                .GetAsync($"{Api}/me/trusted-devices")).ReadAsync<List<TrustedDeviceResponse>>();
            Assert.Equal(2, listed.Count);
            Assert.All(listed, device => Assert.True(device.ExpiresAt <= DateTimeOffset.UtcNow.AddDays(8)));

            await adminClient.PutAsJsonAsync($"{Api}/admin/security-policy", new UpdateSecurityPolicyRequest(0, 30, 12));

            var afterOff = await (await client.LoginAsync(user.Email!, auth.TrustedDevice!.Token)).ReadAsync<AuthResponse>();
            Assert.Equal(AuthStatus.MfaRequired, afterOff.Status);
            Assert.Equal(0, afterOff.Mfa!.RememberDeviceDays);

            var verified = await (await client.PostAsJsonAsync(
                $"{Api}/auth/mfa/verify",
                new VerifyMfaRequest(afterOff.Mfa.ChallengeToken, Totp.Code(sharedKey), RememberDevice: true)))
                .ReadAsync<AuthResponse>();
            Assert.Null(verified.TrustedDevice);
        }
        finally
        {
            await adminClient.PutAsJsonAsync($"{Api}/admin/security-policy", new UpdateSecurityPolicyRequest(30, 30, 12));
        }
    }
}
