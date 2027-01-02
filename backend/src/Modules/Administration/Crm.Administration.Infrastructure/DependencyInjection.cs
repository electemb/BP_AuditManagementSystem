using Crm.Administration.Application;
using Crm.Administration.Domain;
using Crm.Administration.Infrastructure.Persistence;
using Crm.Infrastructure.Common;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Crm.Administration.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers message templates, retention with its nightly job, and the audit log screen.</summary>
    public static IServiceCollection AddAdministrationModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AdministrationDbContext>(db => db
            .UseNpgsql(configuration.RequireCrmConnectionString(), npgsql => npgsql.MigrationsHistoryTable(
                AdministrationDbContext.MigrationsHistoryTable, AdministrationDbContext.Schema))
            .UseSnakeCaseNamingConvention());
        var retention = configuration.GetSection(RetentionOptions.SectionName).Get<RetentionOptions>() ?? new RetentionOptions();
        services.AddSingleton(retention);
        services.AddScoped<IAdministrationRepository, AdministrationRepository>();
        services.AddScoped<AdministrationAccess>();
        services.AddScoped<TemplateService>();
        services.AddScoped<RetentionService>();
        services.AddScoped<RetentionRunner>();
        services.AddScoped<AuditLogService>();
        services.AddValidatorsFromAssemblyContaining<TemplateService>();
        if (retention.Enabled)
        {
            services.AddHostedService<RetentionJob>();
        }

        return services;
    }

    /// <summary>Brings the schema up to date when asked to, then adds the messages and rules that are missing.</summary>
    public static async Task InitialiseAdministrationModuleAsync(
        this IServiceProvider services, bool applyMigrations, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AdministrationDbContext>();
        if (applyMigrations)
        {
            await db.Database.MigrateAsync(cancellationToken);
        }

        var templates = await db.Templates.Select(t => t.Key).ToListAsync(cancellationToken);
        db.Templates.AddRange(StartingTemplates.All().Where(t => !templates.Contains(t.Key)));
        var kinds = await db.RetentionPolicies.Select(p => p.Kind).ToListAsync(cancellationToken);
        db.RetentionPolicies.AddRange(RetentionPolicy.Defaults().Where(p => !kinds.Contains(p.Kind)));
        await db.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Applies the retention rules each night, from two o'clock in India.</summary>
internal sealed class RetentionJob(IServiceScopeFactory scopes, TimeProvider clock, ILogger<RetentionJob> logger) : BackgroundService
{
    private const int StartHour = 2;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Looks every half hour, so a server that was down at two o'clock still does the work that day.
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(30), clock);
        do
        {
            if (clock.GetUtcNow().ToOffset(AdministrationAccess.BusinessOffset).Hour < StartHour)
            {
                continue;
            }

            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<RetentionRunner>().RunAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "The retention job failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

/// <summary>The events of SRS section 3.13 with a first wording. An Admin changes the wording on the screen.</summary>
internal static class StartingTemplates
{
    private static readonly string[] App = ["In-app"];
    private static readonly string[] AppEmail = ["In-app", "Email"];
    private static readonly string[] Everywhere = ["In-app", "Email", "WhatsApp"];
    private static readonly string[] Email = ["Email"];
    private static readonly string[] EmailWhatsApp = ["Email", "WhatsApp"];

    public static IReadOnlyList<MessageTemplate> All()
    {
        var list = new List<MessageTemplate>();
        void Add(string key, string name, string to, DateRule rule, string[] channels, string? line = null) => list.Add(new MessageTemplate(
            key, name, to, rule, channels,
            line ?? $"{name} for {{{{facility}}}}. Open the record: {{{{{(rule == DateRule.Internal ? "link" : "secure_link")}}}}}", list.Count + 1));

        Add("follow_up_due", "Follow-up due", "Sales", DateRule.Internal, AppEmail);
        Add("enrollment_submitted", "Enrollment submitted", "Operations", DateRule.Internal, AppEmail);
        Add("research_high", "Research high finding", "Reviewer", DateRule.Internal, AppEmail);
        Add("quotation_sent", "Quotation sent", "Client", DateRule.NoDate, EmailWhatsApp);
        Add("quotation_accepted", "Quotation accepted", "Sales", DateRule.Internal, AppEmail);
        Add("payment_received", "Payment received", "Sales, Operations", DateRule.Internal, App);
        Add("offer_sent", "Offer sent", "Auditor", DateRule.Internal, Everywhere);
        Add("offer_answered", "Offer accepted, declined or expired", "Operations", DateRule.Internal, AppEmail);
        Add("audit_date_confirmed", "Audit date confirmed", "Client", DateRule.AnnouncedOnly, EmailWhatsApp,
            "Your {{scheme}} audit at {{facility}} is confirmed for {{audit_date}}.");
        Add("semi_announced_window", "Semi-announced window", "Client", DateRule.WindowOnly, Email,
            "Your {{scheme}} audit at {{facility}} will take place between {{window_start}} and {{window_end}}.");
        Add("qualification_expiring", "Qualification expiring", "Auditor, Operations", DateRule.Internal, AppEmail);
        Add("portal_stage_late", "Portal stage late", "Auditor, Operations", DateRule.Internal, AppEmail);
        Add("audit_reviewed", "Audit returned or approved", "Auditor, Operations", DateRule.Internal, AppEmail);
        Add("report_released", "Report released", "Sales, client", DateRule.NoDate, Email,
            "The {{scheme}} report for {{facility}} is ready. Open it here: {{secure_link}}");
        Add("finding_due", "Finding due or overdue", "Facility, Operations", DateRule.NoDate, EmailWhatsApp);
        Add("payable_decided", "Payable approved or paid", "Auditor", DateRule.Internal, AppEmail);
        return list;
    }
}
