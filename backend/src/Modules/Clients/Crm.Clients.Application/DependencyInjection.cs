using Crm.Clients.Application.Billing;
using Crm.Clients.Application.Commercial;
using Crm.Clients.Application.Companies;
using Crm.Clients.Contracts;
using Crm.Clients.Application.Enrollments;
using Crm.Clients.Application.Facilities;
using Crm.Clients.Application.Leads;
using Crm.Clients.Application.Privacy;
using Crm.Clients.Application.Research;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Clients.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddClientsApplication(this IServiceCollection services)
    {
        services.AddScoped<ClientAccess>();
        services.AddScoped<LeadService>();
        services.AddScoped<CompanyService>();
        services.AddScoped<KycService>();
        services.AddScoped<ICompanyDirectory, CompanyDirectory>();
        services.AddScoped<ISchedulingFeed, Scheduling.SchedulingFeed>();
        services.AddScoped<FacilityService>();
        services.AddScoped<ClientOptionsService>();
        services.AddScoped<EnrollmentService>();
        services.AddScoped<EnrollmentApplicationService>();
        services.AddScoped<EnrollmentLinkService>();
        services.AddScoped<ResearchService>();
        services.AddScoped<RateCardService>();
        services.AddScoped<BrandingService>();
        services.AddScoped<QuotationService>();
        services.AddScoped<AgreementService>();
        services.AddScoped<ProformaIssuer>();
        services.AddScoped<BillingService>();
        services.AddScoped<InvoiceService>();
        services.AddScoped<BankAccountService>();
        services.AddScoped<PrivacyService>();

        services.AddValidatorsFromAssemblyContaining<ClientAccess>(includeInternalTypes: true);
        return services;
    }
}
