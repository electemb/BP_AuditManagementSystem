using System.Collections.Concurrent;
using Crm.Identity.Application.Abstractions;
using Crm.Identity.Domain.Users;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Crm.IntegrationTests;

/// <summary>
/// Hosts the real API in memory against a real PostgreSQL database that is dropped and
/// recreated for each test run. Start the server first with scripts/dev-db.sh, or point
/// CRM_TEST_DB at another server.
/// </summary>
public sealed class CrmApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "correct horse battery staple";

    private static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("CRM_TEST_DB")
        ?? "Host=localhost;Port=5440;Database=bp_audit_crm_test;Username=crm;Include Error Detail=true";

    private static readonly string StorageRoot = Path.Combine(Path.GetTempPath(), "bp-audit-crm-test-files");

    public CapturingNotifier Notifier { get; } = new();

    public async Task InitializeAsync()
    {
        var target = new NpgsqlConnectionStringBuilder(ConnectionString);
        var admin = new NpgsqlConnectionStringBuilder(ConnectionString) { Database = "postgres", Pooling = false };

        await using var connection = new NpgsqlConnection(admin.ConnectionString);
        await connection.OpenAsync();
        foreach (var sql in new[]
                 {
                     $"DROP DATABASE IF EXISTS \"{target.Database}\" WITH (FORCE)",
                     $"CREATE DATABASE \"{target.Database}\"",
                 })
        {
            await using var command = new NpgsqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync();
        }
    }

    Task IAsyncLifetime.DisposeAsync()
    {
        if (Directory.Exists(StorageRoot))
        {
            Directory.Delete(StorageRoot, recursive: true);
        }

        return Task.CompletedTask;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Crm", ConnectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("RateLimiting:AuthPermitsPerMinute", "100000");
        builder.UseSetting("RateLimiting:PublicFormPermitsPerMinute", "100000");
        builder.UseSetting("Identity:Jwt:SigningKey", "integration-test-signing-key-0123456789-abcdef");
        builder.UseSetting("Identity:RefreshReuseGraceSeconds", "0");
        builder.UseSetting("Storage:LocalRoot", StorageRoot);
        builder.ConfigureTestServices(services =>
        {
            services.AddScoped<IIdentityNotifier>(_ => Notifier);
        });
    }

    /// <summary>Creates an active user with <see cref="Password"/>, bypassing the invitation email.</summary>
    public async Task<User> CreateUserAsync(string role, UserType userType = UserType.Employee)
    {
        await using var scope = Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();

        var user = User.Invite($"{Guid.NewGuid():N}@example.com", $"Test {role}", userType, DateTimeOffset.UtcNow);
        user.AcceptInvitation();
        Assert.True((await users.CreateAsync(user, Password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        return user;
    }

    /// <summary>Stands in for following the invitation: gives an invited account its password.</summary>
    public async Task ActivateAsync(string email)
    {
        await using var scope = Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();

        var user = await users.FindByEmailAsync(email);
        Assert.NotNull(user);
        Assert.Equal(UserStatus.Invited, user.Status);
        user.AcceptInvitation();
        Assert.True((await users.AddPasswordAsync(user, Password)).Succeeded);
    }
}

/// <summary>Stands in for email: keeps the links so a test can follow them.</summary>
public sealed class CapturingNotifier : IIdentityNotifier
{
    private readonly ConcurrentDictionary<string, Uri> _links = new(StringComparer.OrdinalIgnoreCase);

    public Uri LinkFor(string email) => _links[email];

    public Task SendInvitationAsync(User user, Uri setPasswordLink, CancellationToken cancellationToken) =>
        Capture(user, setPasswordLink);

    public Task SendPasswordResetAsync(User user, Uri resetLink, CancellationToken cancellationToken) =>
        Capture(user, resetLink);

    private Task Capture(User user, Uri link)
    {
        _links[user.Email!] = link;
        return Task.CompletedTask;
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<CrmApiFactory>
{
    public const string Name = "API";
}
