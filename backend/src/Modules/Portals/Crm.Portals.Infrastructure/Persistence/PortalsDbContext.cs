using Crm.Portals.Domain;
using Microsoft.EntityFrameworkCore;

namespace Crm.Portals.Infrastructure.Persistence;

public sealed class PortalsDbContext(DbContextOptions<PortalsDbContext> options) : DbContext(options)
{
    public const string Schema = "portals";
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public DbSet<Scheme> Schemes => Set<Scheme>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<Scheme>(scheme =>
        {
            scheme.ToTable("schemes");
            scheme.Property(s => s.Id).ValueGeneratedNever();
            scheme.Property(s => s.Code).HasMaxLength(Scheme.CodeMaxLength);
            scheme.HasIndex(s => s.Code).IsUnique();
            scheme.Property(s => s.Name).HasMaxLength(Scheme.NameMaxLength);
            scheme.Property(s => s.PortalName).HasMaxLength(Scheme.NameMaxLength);
            scheme.Property(s => s.PortalUrl).HasMaxLength(Scheme.UrlMaxLength);
            scheme.Property(s => s.FacilityIdLabel).HasMaxLength(Scheme.NameMaxLength);
            scheme.Property(s => s.Qualification).HasMaxLength(Scheme.QualificationMaxLength);
            scheme.Property(s => s.LateAfterDays).HasDefaultValue(7);
            scheme.OwnsMany(s => s.Severities, severity => severity.ToJson());
            scheme.Property(s => s.Status).HasConversion<string>().HasMaxLength(10);
        });
    }
}
