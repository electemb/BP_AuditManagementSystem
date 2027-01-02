using Crm.Identity.Application.Account;
using Crm.Identity.Application.Administration;
using Crm.Identity.Contracts.Directory;
using Crm.Identity.Application.Authentication;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Identity.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services)
    {
        services.AddScoped<SignInService>();
        services.AddScoped<SessionService>();
        services.AddScoped<TrustedDeviceService>();
        services.AddScoped<AuthenticatorEnrollment>();
        services.AddScoped<PasswordService>();
        services.AddScoped<AccountService>();
        services.AddScoped<UserAdminService>();
        services.AddScoped<IAuditorLogins, AuditorLogins>();
        services.AddScoped<SecurityAdminService>();

        services.AddValidatorsFromAssemblyContaining<IdentityModuleOptions>(includeInternalTypes: true);
        return services;
    }
}
