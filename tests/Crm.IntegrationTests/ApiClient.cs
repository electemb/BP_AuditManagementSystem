using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Crm.Identity.Contracts.Auth;

namespace Crm.IntegrationTests;

/// <summary>Small helpers that keep the tests about behaviour rather than HTTP plumbing.</summary>
internal static class ApiClient
{
    public const string Api = "/api/v1";

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<T>(body, JsonSerializerOptions.Web)!;
    }

    public static async Task<string> ReadProblemCodeAsync(this HttpResponseMessage response, HttpStatusCode expected)
    {
        var problem = await response.ReadAsync<JsonElement>(expected);
        return problem.GetProperty("code").GetString()!;
    }

    public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string? deviceToken = null) =>
        client.PostAsJsonAsync($"{Api}/auth/login", new LoginRequest(email, CrmApiFactory.Password, deviceToken));

    public static HttpClient WithBearer(this HttpClient client, string accessToken)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    /// <summary>A client signed in as a new user with the role, whatever the role's two-factor rule.</summary>
    public static async Task<(HttpClient Client, Guid UserId)> SignedInAsync(this CrmApiFactory factory, string role)
    {
        var user = await factory.CreateUserAsync(role);
        return (await factory.SignedInAsAsync(user.Email!), user.Id);
    }

    /// <summary>A client signed in as an account that has its password, setting up two-factor when the role asks for it.</summary>
    public static async Task<HttpClient> SignedInAsAsync(this CrmApiFactory factory, string email)
    {
        var login = await (await factory.CreateClient().LoginAsync(email)).ReadAsync<AuthResponse>();
        var tokens = login.Status == AuthStatus.Authenticated
            ? login.Tokens!
            : (await factory.CreateClient().EnrollAndSignInAsync(email)).Auth.Tokens!;
        return factory.CreateClient().WithBearer(tokens.AccessToken);
    }

    /// <summary>Signs in an account whose role requires two-factor, setting up the authenticator on the way.</summary>
    public static async Task<(AuthResponse Auth, string SharedKey)> EnrollAndSignInAsync(
        this HttpClient client, string email, bool rememberDevice = false)
    {
        var challenge = await (await client.LoginAsync(email)).ReadAsync<AuthResponse>();
        Assert.Equal(AuthStatus.MfaEnrollmentRequired, challenge.Status);

        var setup = await (await client.PostAsJsonAsync(
            $"{Api}/auth/mfa/enrollment/start", new StartMfaEnrollmentRequest(challenge.Mfa!.ChallengeToken)))
            .ReadAsync<MfaSetupResponse>();

        var auth = await (await client.PostAsJsonAsync(
            $"{Api}/auth/mfa/enrollment/confirm",
            new ConfirmMfaEnrollmentRequest(challenge.Mfa.ChallengeToken, Totp.Code(setup.SharedKey), rememberDevice)))
            .ReadAsync<AuthResponse>();

        Assert.Equal(AuthStatus.Authenticated, auth.Status);
        return (auth, setup.SharedKey);
    }
}
