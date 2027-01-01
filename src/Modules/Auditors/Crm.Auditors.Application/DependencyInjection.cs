using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Auditors.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddAuditorsApplication(this IServiceCollection services)
    {
        services.AddScoped<AuditorAccess>();
        services.AddScoped<AuditorReader>();
        services.AddScoped<AuditorService>();
        services.AddScoped<AuditorCvService>();
        services.AddScoped<MyProfileService>();
        services.AddScoped<ConductService>();
        services.AddScoped<AuditFirmService>();
        services.AddScoped<Contracts.IAuditorRoster, AuditorRoster>();

        services.AddValidatorsFromAssemblyContaining<AuditorAccess>(includeInternalTypes: true);
        return services;
    }
}
