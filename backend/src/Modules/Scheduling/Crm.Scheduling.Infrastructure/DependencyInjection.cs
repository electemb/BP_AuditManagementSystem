using Crm.Scheduling.Application;
using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Infrastructure.Persistence;
using Crm.Infrastructure.Common;
using Crm.Portals.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Scheduling.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers the scheduling module: audits, their dates and offers.</summary>
    public static IServiceCollection AddSchedulingModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSchedulingApplication();
        services.AddDbContext<SchedulingDbContext>(db => db
            .UseNpgsql(configuration.RequireCrmConnectionString(), npgsql => npgsql.MigrationsHistoryTable(
                SchedulingDbContext.MigrationsHistoryTable, SchedulingDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<ISchedulingUnitOfWork>(sp => sp.GetRequiredService<SchedulingDbContext>());
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddScoped<IOfferRepository, OfferRepository>();
        services.AddScoped<IVisitRepository, VisitRepository>();
        services.AddScoped<IExpenseRepository, ExpenseRepository>();
        services.AddScoped<IReviewRepository, ReviewRepository>();
        services.AddScoped<IPortalRepository, PortalRepository>();
        services.AddScoped<ISchemeUsage, SchemeUsage>();
        services.AddScoped<IFindingRepository, FindingRepository>();
        services.AddScoped<IPayableRepository, PayableRepository>();
        services.AddScoped<Crm.SharedKernel.Retention.IRetentionTask, AuditRetention>();
        services.AddScoped<Crm.SharedKernel.Retention.IRetentionTask, CheckInRetention>();
        services.AddScoped<IAllocationSettingsRepository, AllocationSettingsRepository>();
        return services;
    }

    public static async Task InitialiseSchedulingModuleAsync(
        this IServiceProvider services, bool applyMigrations, CancellationToken cancellationToken = default)
    {
        if (!applyMigrations)
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SchedulingDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
