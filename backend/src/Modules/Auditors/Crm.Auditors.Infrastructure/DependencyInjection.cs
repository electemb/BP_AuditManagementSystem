using Crm.Auditors.Application;
using Crm.Auditors.Application.Abstractions;
using Crm.Auditors.Infrastructure.Persistence;
using Crm.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Auditors.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers the auditors module: the auditor pool and audit firms.</summary>
    public static IServiceCollection AddAuditorsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddAuditorsApplication();
        services.AddDbContext<AuditorsDbContext>(db => db
            .UseNpgsql(configuration.RequireCrmConnectionString(), npgsql => npgsql.MigrationsHistoryTable(
                AuditorsDbContext.MigrationsHistoryTable, AuditorsDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IAuditorsUnitOfWork>(sp => sp.GetRequiredService<AuditorsDbContext>());
        services.AddScoped<IAuditorRepository, AuditorRepository>();
        services.AddScoped<IAuditFirmRepository, AuditFirmRepository>();
        services.AddScoped<IConductRepository, ConductRepository>();
        services.AddScoped<Crm.SharedKernel.Retention.IRetentionTask, BankDetailsRetention>();
        return services;
    }

    public static async Task InitialiseAuditorsModuleAsync(
        this IServiceProvider services, bool applyMigrations, CancellationToken cancellationToken = default)
    {
        if (!applyMigrations)
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AuditorsDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
