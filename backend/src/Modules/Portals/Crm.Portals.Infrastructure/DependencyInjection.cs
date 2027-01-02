using Crm.Infrastructure.Common;
using Crm.Portals.Contracts;
using Crm.Portals.Domain;
using Crm.Portals.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Portals.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers the scheme catalogue. Scheme administration and portal tracking come later.</summary>
    public static IServiceCollection AddPortalsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<PortalsDbContext>(db => db
            .UseNpgsql(configuration.RequireCrmConnectionString(), npgsql => npgsql.MigrationsHistoryTable(
                PortalsDbContext.MigrationsHistoryTable, PortalsDbContext.Schema))
            .UseSnakeCaseNamingConvention());
        services.AddScoped<ISchemeDirectory, SchemeDirectory>();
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
            Scheme.Create("SMETA", "Sedex SMETA", "Sedex", "https://www.sedex.com", "Sedex site reference", true, SchemeStatus.Live, 1),
            Scheme.Create("HIGG", "Higg FEM", "Worldly", "https://worldly.io", "Worldly facility ID", true, SchemeStatus.Live, 2),
            Scheme.Create("SLCP", "SLCP", "Gateway", "https://slconvergence.org", "Facility ID", false, SchemeStatus.Draft, 3));
        await db.SaveChangesAsync(cancellationToken);
    }
}
