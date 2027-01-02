using Crm.Clients.Application;
using Crm.Clients.Application.Abstractions;
using Crm.Clients.Infrastructure.Persistence;
using Crm.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Clients.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers the clients module: leads, companies, contacts, KYC documents and facilities.</summary>
    public static IServiceCollection AddClientsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddClientsApplication();
        services.AddDbContext<ClientsDbContext>(db => db
            .UseNpgsql(configuration.RequireCrmConnectionString(), npgsql => npgsql.MigrationsHistoryTable(
                ClientsDbContext.MigrationsHistoryTable, ClientsDbContext.Schema))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IClientsUnitOfWork>(sp => sp.GetRequiredService<ClientsDbContext>());
        services.AddScoped<ILeadRepository, LeadRepository>();
        services.AddScoped<ICompanyRepository, CompanyRepository>();
        services.AddScoped<IFacilityRepository, FacilityRepository>();
        services.AddScoped<IEnrollmentRepository, EnrollmentRepository>();
        services.AddScoped<IResearchRepository, ResearchRepository>();
        services.AddScoped<ICommercialRepository, CommercialRepository>();
        services.AddScoped<IQuotationRepository, QuotationRepository>();
        services.AddScoped<IAgreementRepository, AgreementRepository>();
        services.AddScoped<IBillingRepository, BillingRepository>();
        services.AddScoped<IPrivacyRepository, PrivacyRepository>();
        services.AddScoped<Crm.SharedKernel.Retention.IRetentionTask, KycRetention>();
        services.AddScoped<Crm.SharedKernel.Retention.IRetentionTask, LeadRetention>();
        services.AddScoped<Crm.SharedKernel.Retention.IRetentionTask, ConsentRetention>();
        return services;
    }

    public static async Task InitialiseClientsModuleAsync(
        this IServiceProvider services, bool applyMigrations, CancellationToken cancellationToken = default)
    {
        if (!applyMigrations)
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ClientsDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
