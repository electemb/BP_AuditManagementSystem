using Crm.Infrastructure.Common.Auditing;
using Crm.Infrastructure.Common.Files;
using Crm.Infrastructure.Common.Persistence;
using Crm.Infrastructure.Common.Security;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Retention;
using Crm.SharedKernel.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Infrastructure.Common;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Crm";

    /// <summary>Registers the audit log, file storage and field encryption that modules share.</summary>
    public static IServiceCollection AddCrmInfrastructureCommon(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<SharedDbContext>(db => db
            .UseNpgsql(configuration.RequireCrmConnectionString(), npgsql => npgsql.MigrationsHistoryTable(
                SharedDbContext.MigrationsHistoryTable, SharedDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddOptions<FileStorageOptions>().Bind(configuration.GetSection(FileStorageOptions.SectionName));
        services.AddScoped<IAuditTrail, AuditTrail>();
        services.AddScoped<IAuditLogReader, AuditTrail>();
        services.AddScoped<IRetentionTask, AuditLogRetention>();
        services.AddScoped<IFileStore, LocalFileStore>();
        services.AddSingleton<IFieldProtector, DataProtectionFieldProtector>();
        return services;
    }

    public static async Task InitialiseSharedInfrastructureAsync(
        this IServiceProvider services, bool applyMigrations, CancellationToken cancellationToken = default)
    {
        if (!applyMigrations)
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SharedDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
        await AuditTrail.ChainExistingAsync(db, cancellationToken);
    }

    /// <summary>The one database every module uses, each in its own schema.</summary>
    public static string RequireCrmConnectionString(this IConfiguration configuration) =>
        configuration.GetConnectionString(ConnectionStringName) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is missing. Set ConnectionStrings__{ConnectionStringName}.");
}
