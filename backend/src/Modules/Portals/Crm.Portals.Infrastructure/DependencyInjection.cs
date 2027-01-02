using Crm.Infrastructure.Common;
using Crm.Portals.Application;
using Crm.Portals.Contracts;
using Crm.Portals.Domain;
using Crm.Portals.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Portals.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers the scheme catalogue and its administration.</summary>
    public static IServiceCollection AddPortalsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<PortalsDbContext>(db => db
            .UseNpgsql(configuration.RequireCrmConnectionString(), npgsql => npgsql.MigrationsHistoryTable(
                PortalsDbContext.MigrationsHistoryTable, PortalsDbContext.Schema))
            .UseSnakeCaseNamingConvention());
        services.AddScoped<ISchemeDirectory, SchemeDirectory>();
        services.AddScoped<ISchemeRepository, SchemeRepository>();
        services.AddScoped<SchemeService>();
        services.AddValidatorsFromAssemblyContaining<SchemeService>();
        return services;
    }

    /// <summary>Brings the schema up to date when asked to, then adds the starting schemes to an empty catalogue.</summary>
    public static async Task InitialisePortalsModuleAsync(
        this IServiceProvider services, bool applyMigrations, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PortalsDbContext>();
        if (applyMigrations)
        {
            await db.Database.MigrateAsync(cancellationToken);
        }

        if (await db.Schemes.AnyAsync(cancellationToken))
        {
            return;
        }

        db.Schemes.AddRange(
            Scheme.Create("SMETA", new SchemeProfile("Sedex SMETA", "Sedex", "https://www.sedex.com", "Sedex site reference", "Registered social compliance auditor"),
                new SchemeTracking(true, ["Reference created", "Audit in portal", "Draft report", "Published"], 5, true,
                    [new("Business critical", 14), new("Critical", 30), new("Major", 60), new("Minor", 90)]), SchemeStatus.Live, 1),
            Scheme.Create("HIGG", new SchemeProfile("Higg FEM", "Worldly", "https://worldly.io", "Worldly facility ID", "Approved FEM verifier"),
                new SchemeTracking(true, ["Module shared", "Verification started", "Verification submitted", "Verified"], 7, false, [new("Major", 45), new("Minor", 90)]), SchemeStatus.Live, 2),
            Scheme.Create("SLCP", new SchemeProfile("SLCP", "Gateway", "https://slconvergence.org", "Facility ID", "Approved verifier"),
                new SchemeTracking(false, ["Data shared", "Verification", "Verified"], 7, false, [new("Major", 60), new("Minor", 90)]), SchemeStatus.Draft, 3));
        await db.SaveChangesAsync(cancellationToken);
    }
}
