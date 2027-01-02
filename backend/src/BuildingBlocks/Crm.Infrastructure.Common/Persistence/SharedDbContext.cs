using Crm.Infrastructure.Common.Auditing;
using Crm.Infrastructure.Common.Files;
using Microsoft.EntityFrameworkCore;

namespace Crm.Infrastructure.Common.Persistence;

/// <summary>Tables every module relies on but none owns: the audit log and the file register.</summary>
public sealed class SharedDbContext(DbContextOptions<SharedDbContext> options) : DbContext(options)
{
    public const string Schema = "shared";
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public DbSet<StoredFile> StoredFiles => Set<StoredFile>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<AuditEntry>(entry =>
        {
            entry.ToTable("audit_entries");
            entry.Property(e => e.Id).ValueGeneratedNever();
            entry.Property(e => e.Action).HasMaxLength(40);
            entry.Property(e => e.EntityType).HasMaxLength(60);
            entry.Property(e => e.EntityName).HasMaxLength(300);
            entry.Property(e => e.Detail).HasMaxLength(1000);
            entry.Property(e => e.Reason).HasMaxLength(500);
            entry.Property(e => e.IpAddress).HasMaxLength(64);
            entry.Property(e => e.PreviousHash).HasMaxLength(AuditEntry.HashLength);
            entry.Property(e => e.Hash).HasMaxLength(AuditEntry.HashLength);
            entry.HasIndex(e => e.Number).IsUnique();
            entry.HasIndex(e => e.OccurredAt);
            entry.HasIndex(e => new { e.EntityType, e.EntityId });
        });

        modelBuilder.Entity<StoredFile>(file =>
        {
            file.ToTable("stored_files");
            file.Property(f => f.Id).ValueGeneratedNever();
            file.Property(f => f.StorageKey).HasMaxLength(200);
            file.Property(f => f.FileName).HasMaxLength(260);
            file.Property(f => f.ContentType).HasMaxLength(120);
            file.Property(f => f.Sha256).HasMaxLength(64);
        });
    }
}
