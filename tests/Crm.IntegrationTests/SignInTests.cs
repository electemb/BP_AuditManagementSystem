using System.Net;
using System.Net.Http.Json;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Account;
using Crm.Identity.Contracts.Admin;
using Crm.Identity.Contracts.Auth;
using Crm.Identity.Domain.Users;
using static Crm.IntegrationTests.ApiClient;

namespace Crm.IntegrationTests;

[Collection(ApiCollection.Name)]
public class SignInTests(CrmApiFactory factory)
{
    [Fact]
    public async Task A_role_without_mandatory_mfa_signs_in_with_the_password_alone()
    {
        var user = await factory.CreateUserAsync(RoleNames.Sales);
        var client = factory.CreateClient();

        var auth = await (await client.LoginAsync(user.Email!)).ReadAsync<AuthResponse>();

        Assert.Equal(AuthStatus.Authenticated, auth.Status);
        var profile = await (await client.WithBearer(auth.Tokens!.AccessToken).GetAsync($"{Api}/me")).ReadAsync<ProfileResponse>();
        Assert.Equal([RoleNames.Sales], profile.Roles);
        Assert.Equal("All", profile.Permissions[Permissions.Leads.Create]);
        Assert.Equal("Own", profile.Permissions[Permissions.Enrollment.ViewUnmasked]);
        Assert.False(profile.MfaRequired);
    }

    [Fact]
    public async Task A_wrong_password_and_an_unknown_email_get_the_same_answer()
    {
        var user = await factory.CreateUserAsync(RoleNames.Sales);
        var client = factory.CreateClient();

        var wrongPassword = await client.PostAsJsonAsync($"{Api}/auth/login", new LoginRequest(user.Email!, "not the password"));
        var unknownEmail = await client.PostAsJsonAsync($"{Api}/auth/login", new LoginRequest("nobody@example.com", "not the password"));

        Assert.Equal("auth.invalid_credentials", await wrongPassword.ReadProblemCodeAsync(HttpStatusCode.Unauthorized));
        Assert.Equal("auth.invalid_credentials", await unknownEmail.ReadProblemCodeAsync(HttpStatusCode.Unauthorized));
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_even_for_the_right_password()
    {
        var user = await factory.CreateUserAsync(RoleNames.Sales);
        var client = factory.CreateClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await client.PostAsJsonAsync($"{Api}/auth/login", new LoginRequest(user.Email!, "not the password"));
        }

        var response = await client.LoginAsync(user.Email!);
        Assert.Equal("auth.locked_out", await response.ReadProblemCodeAsync(HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task A_role_with_mandatory_mfa_must_set_up_an_authenticator_at_first_sign_in()
    {
        var user = await factory.CreateUserAsync(RoleNames.Operations);
        var client = factory.CreateClient();

        var (auth, _) = await client.EnrollAndSignInAsync(user.Email!);

        Assert.Equal(10, auth.RecoveryCodes!.Count);
        Assert.Null(auth.TrustedDevice);
        var profile = await (await client.WithBearer(auth.Tokens!.AccessToken).GetAsync($"{Api}/me")).ReadAsync<ProfileResponse>();
        Assert.True(profile.MfaEnabled);
        Assert.True(profile.MfaRequired);
    }

    [Fact]
    public async Task After_enrollment_every_sign_in_needs_a_code_and_a_wrong_code_is_refused()
    {
        var user = await factory.CreateUserAsync(RoleNames.Finance);
        var client = factory.CreateClient();
        var (_, sharedKey) = await client.EnrollAndSignInAsync(user.Email!);

        var challenge = await (await client.LoginAsync(user.Email!)).ReadAsync<AuthResponse>();
        Assert.Equal(AuthStatus.MfaRequired, challenge.Status);
        Assert.Null(challenge.Tokens);

        var wrong = await client.PostAsJsonAsync($"{Api}/auth/mfa/verify", new VerifyMfaRequest(challenge.Mfa!.ChallengeToken, "000000"));
        Assert.Equal("auth.invalid_code", await wrong.ReadProblemCodeAsync(HttpStatusCode.BadRequest));

        var right = await (await client.PostAsJsonAsync(
            $"{Api}/auth/mfa/verify", new VerifyMfaRequest(challenge.Mfa.ChallengeToken, Totp.Code(sharedKey))))
            .ReadAsync<AuthResponse>();
        Assert.Equal(AuthStatus.Authenticated, right.Status);
    }

    [Fact]
    public async Task A_remembered_device_skips_the_code_and_another_device_does_not()
    {
        var user = await factory.CreateUserAsync(RoleNames.Reviewer);
        var client = factory.CreateClient();
        var (first, _) = await client.EnrollAndSignInAsync(user.Email!, rememberDevice: true);

        Assert.NotNull(first.TrustedDevice);
        Assert.InRange(first.TrustedDevice.ExpiresAt, DateTimeOffset.UtcNow.AddDays(29), DateTimeOffset.UtcNow.AddDays(31));

        var sameDevice = await (await client.LoginAsync(user.Email!, first.TrustedDevice.Token)).ReadAsync<AuthResponse>();
        var otherDevice = await (await client.LoginAsync(user.Email!)).ReadAsync<AuthResponse>();
        var forgedToken = await (await client.LoginAsync(user.Email!, "not-a-real-device-token")).ReadAsync<AuthResponse>();

        Assert.Equal(AuthStatus.Authenticated, sameDevice.Status);
        Assert.Equal(AuthStatus.MfaRequired, otherDevice.Status);
        Assert.Equal(30, otherDevice.Mfa!.RememberDeviceDays);
        Assert.Equal(AuthStatus.MfaRequired, forgedToken.Status);
    }

    [Fact]
    public async Task One_users_device_token_does_not_work_for_another_user()
    {
        var owner = await factory.CreateUserAsync(RoleNames.Reviewer);
        var other = await factory.CreateUserAsync(RoleNames.Reviewer);
        var client = factory.CreateClient();
        var (ownerAuth, _) = await client.EnrollAndSignInAsync(owner.Email!, rememberDevice: true);
        await client.EnrollAndSignInAsync(other.Email!);

        var attempt = await (await client.LoginAsync(other.Email!, ownerAuth.TrustedDevice!.Token)).ReadAsync<AuthResponse>();

        Assert.Equal(AuthStatus.MfaRequired, attempt.Status);
    }

    [Fact]
    public async Task A_revoked_device_asks_for_a_code_again()
    {
        var user = await factory.CreateUserAsync(RoleNames.Operations);
        var client = factory.CreateClient();
        var (auth, _) = await client.EnrollAndSignInAsync(user.Email!, rememberDevice: true);
        var authed = factory.CreateClient().WithBearer(auth.Tokens!.AccessToken);

        var devices = await (await authed.GetAsync($"{Api}/me/trusted-devices")).ReadAsync<List<TrustedDeviceResponse>>();
        var device = Assert.Single(devices);
        Assert.Equal(HttpStatusCode.NoContent, (await authed.DeleteAsync($"{Api}/me/trusted-devices/{device.Id}")).StatusCode);

        var next = await (await client.LoginAsync(user.Email!, auth.TrustedDevice!.Token)).ReadAsync<AuthResponse>();
        Assert.Equal(AuthStatus.MfaRequired, next.Status);
    }

    [Fact]
    public async Task A_recovery_code_signs_in_once()
    {
        var user = await factory.CreateUserAsync(RoleNames.Finance);
        var client = factory.CreateClient();
        var (auth, _) = await client.EnrollAndSignInAsync(user.Email!);
        var recoveryCode = auth.RecoveryCodes![0];

        var firstChallenge = await (await client.LoginAsync(user.Email!)).ReadAsync<AuthResponse>();
        var firstUse = await (await client.PostAsJsonAsync(
            $"{Api}/auth/mfa/recovery", new RecoveryCodeRequest(firstChallenge.Mfa!.ChallengeToken, recoveryCode)))
            .ReadAsync<AuthResponse>();
        Assert.Equal(AuthStatus.Authenticated, firstUse.Status);

        var secondChallenge = await (await client.LoginAsync(user.Email!)).ReadAsync<AuthResponse>();
        var secondUse = await client.PostAsJsonAsync(
            $"{Api}/auth/mfa/recovery", new RecoveryCodeRequest(secondChallenge.Mfa!.ChallengeToken, recoveryCode));
        Assert.Equal("auth.invalid_recovery_code", await secondUse.ReadProblemCodeAsync(HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task An_mfa_challenge_cannot_be_used_as_an_access_token()
    {
        var user = await factory.CreateUserAsync(RoleNames.Operations);
        var client = factory.CreateClient();
        var challenge = await (await client.LoginAsync(user.Email!)).ReadAsync<AuthResponse>();

        var response = await factory.CreateClient().WithBearer(challenge.Mfa!.ChallengeToken).GetAsync($"{Api}/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task An_invited_external_auditor_sets_a_password_then_enrolls_in_mfa()
    {
        var admin = await factory.CreateUserAsync(RoleNames.Admin);
        var (adminAuth, _) = await factory.CreateClient().EnrollAndSignInAsync(admin.Email!);
        var adminClient = factory.CreateClient().WithBearer(adminAuth.Tokens!.AccessToken);
        var email = $"{Guid.NewGuid():N}@auditor.example";

        var invited = await (await adminClient.PostAsJsonAsync(
            $"{Api}/admin/users", new InviteUserRequest(email, "Anitha Joseph", nameof(UserType.Auditor), [RoleNames.ExternalAuditor])))
            .ReadAsync<UserSummaryResponse>();
        Assert.Equal(nameof(UserStatus.Invited), invited.Status);

        var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.LoginAsync(email)).StatusCode);

        var query = System.Web.HttpUtility.ParseQueryString(factory.Notifier.LinkFor(email).Query);
        var weak = await client.PostAsJsonAsync(
            $"{Api}/auth/password/reset", new ResetPasswordRequest(Guid.Parse(query["uid"]!), query["token"]!, "short"));
        Assert.Equal("account.password_rejected", await weak.ReadProblemCodeAsync(HttpStatusCode.BadRequest));

        var set = await client.PostAsJsonAsync(
            $"{Api}/auth/password/reset",
            new ResetPasswordRequest(Guid.Parse(query["uid"]!), query["token"]!, CrmApiFactory.Password));
        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);

        var (auth, _) = await client.EnrollAndSignInAsync(email);
        var profile = await (await client.WithBearer(auth.Tokens!.AccessToken).GetAsync($"{Api}/me")).ReadAsync<ProfileResponse>();
        Assert.Equal(nameof(UserType.Auditor), profile.UserType);
        Assert.Equal("Own", profile.Permissions[Permissions.Offers.Respond]);
        Assert.DoesNotContain(Permissions.Research.Read, profile.Permissions.Keys);
    }

    [Fact]
    public async Task A_role_cannot_be_given_to_the_wrong_kind_of_user()
    {
        var admin = await factory.CreateUserAsync(RoleNames.Admin);
        var (adminAuth, _) = await factory.CreateClient().EnrollAndSignInAsync(admin.Email!);
        var adminClient = factory.CreateClient().WithBearer(adminAuth.Tokens!.AccessToken);

        var response = await adminClient.PostAsJsonAsync(
            $"{Api}/admin/users",
            new InviteUserRequest($"{Guid.NewGuid():N}@client.example", "A Customer", nameof(UserType.Customer), [RoleNames.Admin]));

        Assert.Equal("users.roles_not_assignable", await response.ReadProblemCodeAsync(HttpStatusCode.BadRequest));
    }
}
