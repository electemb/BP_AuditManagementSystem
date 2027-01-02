using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Scheduling.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddSchedulingApplication(this IServiceCollection services)
    {
        services.AddScoped<SchedulingAccess>();
        services.AddScoped<SchedulingReader>();
        services.AddScoped<AuditIntake>();
        services.AddScoped<AllocationService>();
        services.AddScoped<OfferService>();
        services.AddScoped<AuditService>();
        services.AddScoped<CalendarService>();
        services.AddScoped<MyWorkService>();
        services.AddScoped<AllocationSettingsService>();
        services.AddScoped<VisitReader>();
        services.AddScoped<VisitService>();
        services.AddScoped<MyVisitService>();
        services.AddScoped<ExpenseService>();
        services.AddScoped<ReviewService>();
        services.AddScoped<PortalGate>();
        services.AddScoped<PortalService>();
        services.AddScoped<FindingService>();
        services.AddScoped<PayableIntake>();
        services.AddScoped<PayableService>();

        services.AddValidatorsFromAssemblyContaining<SchedulingAccess>(includeInternalTypes: true);
        return services;
    }
}
