using Crm.Identity.Application;
using Crm.Identity.Application.Abstractions;
using Crm.Identity.Contracts.Directory;
using Crm.Identity.Domain.Roles;
using Crm.Identity.Domain.Users;
using Crm.Identity.Infrastructure.Notifications;
using Crm.Identity.Infrastructure.Persistence;
using Crm.Identity.Infrastructure.Persistence.Repositories;
using Crm.Identity.Infrastructure.Security;
using Crm.Identity.Infrastructure.Seeding;
using Crm.SharedKernel.Security;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Crm.Identity.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Crm";
    public const int PasswordMinLength = 12;

    /// <summary>Registers the identity module: sign-in, sessions, two-factor, roles and permissions.</summary>
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<IdentityModuleOptions>()
            .Bind(configuration.GetSection(IdentityModuleOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddIdentityApplication();
        services.AddMemoryCache();
        services.AddPersistence(configuration);
        services.AddAspNetIdentity();
        services.AddJwtAuthentication();

        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<ISecretGenerator, SecretGenerator>();
        services.AddScoped<ISessionValidator, SessionValidator>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IIdentityNotifier, LoggingIdentityNotifier>();
        services.AddScoped<IdentitySeeder>();
        return services;
    }

    /// <summary>Brings the identity schema up to date when asked to, then seeds roles, policy and the first administrator.</summary>
    public static async Task InitialiseIdentityModuleAsync(
        this IServiceProvider services, bool applyMigrations, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        if (applyMigrations)
        {
            await scope.ServiceProvider.GetRequiredService<CrmIdentityDbContext>().Database.MigrateAsync(cancellationToken);
        }

        await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync(cancellationToken);
    }

    private static void AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is missing. Set ConnectionStrings__{ConnectionStringName}.");

        services.AddDbContext<CrmIdentityDbContext>(db => db
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(
                CrmIdentityDbContext.MigrationsHistoryTable, CrmIdentityDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<CrmIdentityDbContext>());
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<ITrustedDeviceRepository, TrustedDeviceRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<ISecurityPolicyRepository, SecurityPolicyRepository>();
        services.AddScoped<IUserDirectory, UserDirectory>();
        services.AddScoped<IUserLookup, UserLookup>();
        services.AddScoped<ISecurityLog, SecurityLog>();
        services.AddScoped<Crm.SharedKernel.Retention.IRetentionTask, SecurityEventRetention>();
        services.AddScoped<ISecurityEventLog, SecurityEventLog>();

        // Keys that protect password-reset and invitation links. Kept in the database so the
        // links survive a restart and work across instances.
        services.AddDataProtection()
            .SetApplicationName("bp-audit-crm")
            .PersistKeysToDbContext<CrmIdentityDbContext>();
    }

    private static void AddAspNetIdentity(this IServiceCollection services)
    {
        services.AddIdentityCore<User>(identity =>
            {
                // Length over composition rules (NFR-SEC-02: at least 12 characters).
                identity.Password.RequiredLength = PasswordMinLength;
                identity.Password.RequiredUniqueChars = 5;
                identity.Password.RequireDigit = false;
                identity.Password.RequireLowercase = false;
                identity.Password.RequireUppercase = false;
                identity.Password.RequireNonAlphanumeric = false;

                identity.Lockout.AllowedForNewUsers = true;
                identity.Lockout.MaxFailedAccessAttempts = 5;
                identity.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                identity.User.RequireUniqueEmail = true;
            })
            .AddRoles<Role>()
            .AddEntityFrameworkStores<CrmIdentityDbContext>()
            .AddDefaultTokenProviders();

        // Lifetime of invitation and password-reset links.
        services.Configure<DataProtectionTokenProviderOptions>(tokens => tokens.TokenLifespan = TimeSpan.FromHours(24));
    }

    private static void AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<IdentityModuleOptions>>((bearer, module) =>
            {
                var jwt = module.Value.Jwt;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = JwtTokenService.CreateSigningKey(jwt.SigningKey),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = CrmClaimTypes.Name,
                    RoleClaimType = CrmClaimTypes.Role,
                };
                bearer.Events = new JwtBearerEvents { OnTokenValidated = RejectEndedSessionAsync };
            });
    }

    /// <summary>A valid signature is not enough: the session behind the token must still be alive.</summary>
    private static async Task RejectEndedSessionAsync(TokenValidatedContext context)
    {
        var validator = context.HttpContext.RequestServices.GetRequiredService<ISessionValidator>();
        var sessionClaim = context.Principal?.FindFirst(CrmClaimTypes.SessionId)?.Value;
        if (!Guid.TryParse(sessionClaim, out var sessionId)
            || !await validator.IsActiveAsync(sessionId, context.HttpContext.RequestAborted))
        {
            context.Fail("The session has ended.");
        }
    }
}
