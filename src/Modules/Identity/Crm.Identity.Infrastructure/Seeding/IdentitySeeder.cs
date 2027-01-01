using Crm.Identity.Application;
using Crm.Identity.Application.Abstractions;
using Crm.Identity.Application.Account;
using Crm.Identity.Contracts;
using Crm.Identity.Domain.Policies;
using Crm.Identity.Domain.Roles;
using Crm.Identity.Domain.Users;
using Crm.Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Crm.Identity.Infrastructure.Seeding;

/// <summary>Creates what the module cannot run without. Safe to run at every start.</summary>
internal sealed class IdentitySeeder(
    CrmIdentityDbContext db,
    RoleManager<Role> roleManager,
    UserManager<User> users,
    PasswordService passwords,
    IIdentityNotifier notifier,
    IOptions<IdentityModuleOptions> options,
    IHostEnvironment environment,
    TimeProvider clock)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        await SeedPolicyAsync(cancellationToken);
        await SeedRolesAsync();
        await SeedBootstrapAdminAsync(cancellationToken);
    }

    private async Task SeedPolicyAsync(CancellationToken cancellationToken)
    {
        if (await db.SecurityPolicies.AnyAsync(cancellationToken))
        {
            return;
        }

        var defaults = options.Value.PolicyDefaults;
        var policy = SecurityPolicy.Create(
            defaults.MfaRememberDeviceDays,
            defaults.SessionIdleTimeoutMinutes,
            defaults.SessionLifetimeHours,
            clock.GetUtcNow());

        if (policy.IsFailure)
        {
            throw new InvalidOperationException($"Identity:PolicyDefaults is not valid. {policy.Error.Message}");
        }

        db.SecurityPolicies.Add(policy.Value);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedRolesAsync()
    {
        foreach (var seed in SystemRoles.All)
        {
            if (await roleManager.RoleExistsAsync(seed.Name))
            {
                continue;
            }

            var role = Role.Create(seed.Name, seed.Description, seed.AssignableTo, seed.RequiresMfa, isSystem: true);
            foreach (var grant in seed.Grants)
            {
                role.Grant(grant.Permission, grant.Scope);
            }

            Ensure(await roleManager.CreateAsync(role), $"create role {seed.Name}");
        }
    }

    /// <summary>
    /// With an empty user table nobody could sign in to invite anyone, so the first
    /// administrator comes from configuration. Normally they receive an invitation like any
    /// other user. In Development a password may be configured instead, so a fresh checkout
    /// can be signed in to without reading the log.
    /// </summary>
    private async Task SeedBootstrapAdminAsync(CancellationToken cancellationToken)
    {
        var bootstrap = options.Value.BootstrapAdmin;
        if (bootstrap is null || string.IsNullOrWhiteSpace(bootstrap.Email))
        {
            return;
        }

        var seedPassword = string.IsNullOrWhiteSpace(bootstrap.Password) ? null : bootstrap.Password;
        if (seedPassword is not null && !environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "Identity:BootstrapAdmin:Password is allowed only in Development. Remove it and use the invitation link.");
        }

        var admin = await users.FindByEmailAsync(bootstrap.Email);
        if (admin is null)
        {
            if (await db.Users.AnyAsync(cancellationToken))
            {
                return;
            }

            admin = User.Invite(bootstrap.Email, bootstrap.FullName, UserType.Employee, clock.GetUtcNow());
            Ensure(await users.CreateAsync(admin), "create the bootstrap administrator");
            Ensure(await users.AddToRoleAsync(admin, RoleNames.Admin), "give the bootstrap administrator the Admin role");
            if (seedPassword is null)
            {
                await notifier.SendInvitationAsync(admin, await passwords.CreateSetPasswordLinkAsync(admin), cancellationToken);
            }
        }

        // Never overwrites a password the administrator has already chosen.
        if (seedPassword is not null && admin.Status == UserStatus.Invited && !await users.HasPasswordAsync(admin))
        {
            Ensure(await users.AddPasswordAsync(admin, seedPassword), "set the bootstrap administrator's password");
            admin.AcceptInvitation();
            admin.RecordPasswordChange(clock.GetUtcNow());
            Ensure(await users.UpdateAsync(admin), "activate the bootstrap administrator");
        }
    }

    private static void Ensure(IdentityResult result, string action)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not {action}: {string.Join(" ", result.Errors.Select(e => e.Description))}");
        }
    }
}
