using Crm.Administration.Application;
using Crm.Administration.Domain;
using Microsoft.EntityFrameworkCore;

namespace Crm.Administration.Infrastructure.Persistence;

/// <summary>Message templates and retention rules.</summary>
public sealed class AdministrationDbContext(DbContextOptions<AdministrationDbContext> options) : DbContext(options)
{
    public const string Schema = "administration";
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public DbSet<MessageTemplate> Templates => Set<MessageTemplate>();

    public DbSet<RetentionPolicy> RetentionPolicies => Set<RetentionPolicy>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<MessageTemplate>(template =>
        {
            template.ToTable("message_templates");
            template.Property(t => t.Id).ValueGeneratedNever();
            template.Property(t => t.Key).HasMaxLength(MessageTemplate.KeyMaxLength);
            template.Property(t => t.EventName).HasMaxLength(MessageTemplate.TextMaxLength);
            template.Property(t => t.SentTo).HasMaxLength(MessageTemplate.TextMaxLength);
            template.Property(t => t.DateRule).HasConversion<string>().HasMaxLength(20);
            template.Property(t => t.Subject).HasMaxLength(MessageTemplate.SubjectMaxLength);
            template.Property(t => t.Body).HasMaxLength(MessageTemplate.BodyMaxLength);
            template.Ignore(t => t.Fields);
            template.HasIndex(t => t.Key).IsUnique();
        });

        modelBuilder.Entity<RetentionPolicy>(policy =>
        {
            policy.ToTable("retention_policies");
            policy.Property(p => p.Id).ValueGeneratedNever();
            policy.Property(p => p.Kind).HasConversion<string>().HasMaxLength(30);
            policy.Property(p => p.Unit).HasConversion<string>().HasMaxLength(10);
            policy.Property(p => p.Action).HasConversion<string>().HasMaxLength(10);

            // Two servers can start the job at the same moment. Only the first does the work.
            policy.Property(p => p.LastRunOn).IsConcurrencyToken();
            policy.HasIndex(p => p.Kind).IsUnique();
        });
    }
}

internal sealed class AdministrationRepository(AdministrationDbContext db) : IAdministrationRepository
{
    public async Task<IReadOnlyList<MessageTemplate>> ListTemplatesAsync(CancellationToken cancellationToken) =>
        await db.Templates.AsNoTracking().OrderBy(t => t.SortOrder).ToListAsync(cancellationToken);

    public Task<MessageTemplate?> FindTemplateAsync(Guid id, CancellationToken cancellationToken) => db.Templates.SingleOrDefaultAsync(t => t.Id == id, cancellationToken);

    public async Task<IReadOnlyList<RetentionPolicy>> ListPoliciesAsync(CancellationToken cancellationToken) =>
        [.. (await db.RetentionPolicies.ToListAsync(cancellationToken)).OrderBy(p => p.Kind)];

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public async Task<bool> TryStartAsync(RetentionPolicy policy, DateOnly today, CancellationToken cancellationToken)
    {
        if (!policy.Start(today))
        {
            return false;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            await db.Entry(policy).ReloadAsync(cancellationToken);
            return false;
        }
    }
}
