using Crm.Scheduling.Application.Abstractions;
using Crm.Scheduling.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Crm.Scheduling.Infrastructure.Persistence;

/// <summary>The next number of a series, for example AUD in 2027.</summary>
internal sealed class NumberCounter
{
    public string Series { get; set; } = string.Empty;

    public int Year { get; set; }

    public int LastNumber { get; set; }
}

/// <summary>Audits, their dates and offers. No other module reads these tables.</summary>
public sealed class SchedulingDbContext(DbContextOptions<SchedulingDbContext> options) : DbContext(options), ISchedulingUnitOfWork
{
    public const string Schema = "scheduling";
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public DbSet<Audit> Audits => Set<Audit>();

    public DbSet<AuditScheduleChange> ScheduleChanges => Set<AuditScheduleChange>();

    public DbSet<Offer> Offers => Set<Offer>();

    public DbSet<AllocationSettings> Settings => Set<AllocationSettings>();

    internal DbSet<NumberCounter> Counters => Set<NumberCounter>();

    async Task ISchedulingUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken) =>
        await SaveChangesAsync(cancellationToken);

    async Task<bool> ISchedulingUnitOfWork.TrySaveNewAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            ChangeTracker.Clear();
            return false;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Audit>(audit =>
        {
            audit.ToTable("audits");
            audit.Property(a => a.Id).ValueGeneratedNever();
            audit.Property(a => a.Number).HasMaxLength(Audit.NumberMaxLength);
            audit.Property(a => a.SchemeCode).HasMaxLength(Audit.SchemeCodeMaxLength);
            audit.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            audit.Property(a => a.Communication).HasConversion<string>().HasMaxLength(20);
            audit.Ignore(a => a.IsSecret);
            audit.HasIndex(a => a.Number).IsUnique();
            audit.HasIndex(a => a.ProformaId).IsUnique();
            audit.HasIndex(a => a.Status);
            audit.HasIndex(a => a.AuditorId);
            audit.HasOne(a => a.Schedule).WithOne().HasForeignKey<AuditSchedule>(s => s.AuditId).OnDelete(DeleteBehavior.Cascade);
        });

        // The exact day is kept apart, so that access to it can be restricted in the database (architecture section 6).
        modelBuilder.Entity<AuditSchedule>(schedule =>
        {
            schedule.ToTable("audit_schedule_restricted");
            schedule.HasKey(s => s.AuditId);
            schedule.Property(s => s.AuditId).ValueGeneratedNever();
        });

        modelBuilder.Entity<AuditScheduleChange>(change =>
        {
            change.ToTable("audit_schedule_history_restricted");
            change.Property(c => c.Id).ValueGeneratedNever();
            change.HasIndex(c => c.AuditId);
            change.HasOne<Audit>().WithMany().HasForeignKey(c => c.AuditId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Offer>(offer =>
        {
            offer.ToTable("audit_offers");
            offer.Property(o => o.Id).ValueGeneratedNever();
            offer.Property(o => o.Number).HasMaxLength(Offer.NumberMaxLength);
            offer.Property(o => o.Fee).HasPrecision(12, 2);
            offer.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
            offer.Property(o => o.Note).HasMaxLength(Offer.NoteMaxLength);
            offer.Property(o => o.ReplyChannel).HasMaxLength(Offer.ChannelMaxLength);
            offer.Property(o => o.Reason).HasMaxLength(Offer.ReasonMaxLength);
            offer.Ignore(o => o.IsOpen);
            offer.HasIndex(o => o.Number).IsUnique();
            offer.HasIndex(o => o.AuditorId);

            // One offer at a time may wait for a reply on an audit.
            offer.HasIndex(o => o.AuditId).IsUnique().HasFilter("status = 'Offered'").HasDatabaseName("ux_audit_offers_one_open");
            offer.HasIndex(o => new { o.AuditId, o.CreatedAt });
            offer.HasOne<Audit>().WithMany().HasForeignKey(o => o.AuditId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AllocationSettings>(settings =>
        {
            settings.ToTable("allocation_settings");
            settings.Property(s => s.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<NumberCounter>(counter =>
        {
            counter.ToTable("number_counters");
            counter.HasKey(c => new { c.Series, c.Year });
            counter.Property(c => c.Series).HasMaxLength(10);
        });
    }
}
