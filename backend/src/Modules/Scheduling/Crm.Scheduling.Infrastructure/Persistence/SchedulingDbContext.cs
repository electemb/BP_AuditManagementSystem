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

/// <summary>An audit that was removed when its time was up. Its proforma must not open a new one.</summary>
internal sealed class RemovedAudit
{
    public Guid ProformaId { get; set; }

    public string Number { get; set; } = string.Empty;

    public DateTimeOffset RemovedAt { get; set; }
}

/// <summary>Audits, their dates and offers. No other module reads these tables.</summary>
public sealed class SchedulingDbContext(DbContextOptions<SchedulingDbContext> options) : DbContext(options), ISchedulingUnitOfWork
{
    public const string Schema = "scheduling";
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public DbSet<Audit> Audits => Set<Audit>();

    public DbSet<AuditScheduleChange> ScheduleChanges => Set<AuditScheduleChange>();

    public DbSet<Offer> Offers => Set<Offer>();

    public DbSet<Visit> Visits => Set<Visit>();

    public DbSet<Expense> Expenses => Set<Expense>();

    public DbSet<PortalRecord> PortalRecords => Set<PortalRecord>();

    public DbSet<Finding> Findings => Set<Finding>();

    public DbSet<Payable> Payables => Set<Payable>();

    public DbSet<AuditReview> Reviews => Set<AuditReview>();

    public DbSet<AllocationSettings> Settings => Set<AllocationSettings>();

    internal DbSet<RemovedAudit> RemovedAudits => Set<RemovedAudit>();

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
        catch (DbUpdateException exception) when (
            exception is DbUpdateConcurrencyException
            || exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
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
            audit.Ignore(a => a.DateIsOpen);
            audit.Ignore(a => a.CanCancel);
            audit.Ignore(a => a.AwaitsSubmission);
            audit.Ignore(a => a.IsAfterFieldwork);
            audit.Ignore(a => a.IsReleased);
            audit.Ignore(a => a.CanClose);
            audit.HasIndex(a => a.Number).IsUnique();
            audit.HasIndex(a => a.ProformaId).IsUnique();
            audit.HasIndex(a => a.Status);
            audit.HasIndex(a => a.AuditorId);
            audit.HasOne(a => a.Schedule).WithOne().HasForeignKey<AuditSchedule>(s => s.AuditId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditEvent>(step =>
        {
            step.ToTable("audit_history");
            step.Property(e => e.Id).ValueGeneratedNever();
            step.Property(e => e.Kind).HasConversion<string>().HasMaxLength(20);
            step.Property(e => e.Detail).HasMaxLength(AuditEvent.DetailMaxLength);
            step.Property(e => e.RequestedBy).HasMaxLength(AuditEvent.RequestedByMaxLength);
            step.Property(e => e.Charge).HasPrecision(12, 2);
            step.HasOne<Audit>().WithMany(a => a.History).HasForeignKey(e => e.AuditId).OnDelete(DeleteBehavior.Cascade);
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

        modelBuilder.Entity<Visit>(visit =>
        {
            visit.ToTable("visits");
            visit.Property(v => v.Id).ValueGeneratedNever();
            visit.Property(v => v.ManualReason).HasMaxLength(Visit.ReasonMaxLength);
            visit.Property(v => v.CheckOutReason).HasMaxLength(Visit.ReasonMaxLength);
            visit.Ignore(v => v.OnSite);

            // An audit is visited once.
            visit.HasIndex(v => v.AuditId).IsUnique();
            visit.HasIndex(v => v.AuditorId);
            visit.HasOne<Audit>().WithMany().HasForeignKey(v => v.AuditId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Expense>(expense =>
        {
            expense.ToTable("expenses");
            expense.Property(e => e.Id).ValueGeneratedNever();
            expense.Property(e => e.Number).HasMaxLength(Expense.NumberMaxLength);
            expense.Property(e => e.Type).HasConversion<string>().HasMaxLength(20);
            expense.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
            expense.Property(e => e.From).HasMaxLength(Expense.PlaceMaxLength);
            expense.Property(e => e.To).HasMaxLength(Expense.PlaceMaxLength);
            expense.Property(e => e.Kilometres).HasPrecision(8, 1);
            expense.Property(e => e.Amount).HasPrecision(12, 2);
            expense.Property(e => e.Description).HasMaxLength(Expense.DescriptionMaxLength);
            expense.Property(e => e.ReceiptFileName).HasMaxLength(Expense.FileNameMaxLength);
            expense.Property(e => e.Reason).HasMaxLength(Expense.ReasonMaxLength);
            expense.HasIndex(e => e.Number).IsUnique();
            expense.HasIndex(e => e.AuditId);
            expense.HasIndex(e => e.AuditorId);
            expense.HasIndex(e => e.Status);
            expense.HasOne<Audit>().WithMany().HasForeignKey(e => e.AuditId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PortalRecord>(record =>
        {
            record.ToTable("portal_records");
            record.HasKey(r => r.AuditId);
            record.Property(r => r.AuditId).ValueGeneratedNever();
            record.Property(r => r.Reference).HasMaxLength(PortalRecord.ReferenceMaxLength);
            record.Property(r => r.Link).HasMaxLength(PortalRecord.LinkMaxLength);
            record.Property(r => r.ReleasedThrough).HasConversion<string>().HasMaxLength(20);
            record.Property(r => r.ReportFileName).HasMaxLength(PortalRecord.FileNameMaxLength);
            record.Property(r => r.ReportLinkHash).HasMaxLength(PortalRecord.TokenHashLength);
            record.Property(r => r.Version).IsConcurrencyToken();
            record.HasIndex(r => r.ReportLinkHash).IsUnique();
            record.HasMany(r => r.Steps).WithOne().HasForeignKey(s => s.AuditId).OnDelete(DeleteBehavior.Cascade);
            record.HasOne<Audit>().WithOne().HasForeignKey<PortalRecord>(r => r.AuditId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PortalStep>(step =>
        {
            step.ToTable("portal_stage_history");
            step.HasKey(s => new { s.AuditId, s.Stage });
            step.Property(s => s.Stage).ValueGeneratedNever();
            step.Property(s => s.Name).HasMaxLength(PortalStep.NameMaxLength);
        });

        modelBuilder.Entity<Finding>(finding =>
        {
            finding.ToTable("findings");
            finding.Property(f => f.Id).ValueGeneratedNever();
            finding.Property(f => f.Number).HasMaxLength(Finding.NumberMaxLength);
            finding.Property(f => f.Reference).HasMaxLength(Finding.ReferenceMaxLength);
            finding.Property(f => f.Title).HasMaxLength(Finding.TitleMaxLength);
            finding.Property(f => f.Severity).HasMaxLength(Finding.SeverityMaxLength);

            // Two people can move the same finding at the same moment. Only the first move is kept.
            finding.Property(f => f.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
            finding.HasIndex(f => f.Number).IsUnique();
            finding.HasIndex(f => new { f.AuditId, f.Reference }).IsUnique();
            finding.HasIndex(f => f.DueOn);
            finding.HasOne<Audit>().WithMany().HasForeignKey(f => f.AuditId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Payable>(payable =>
        {
            payable.ToTable("payables");
            payable.Property(p => p.Id).ValueGeneratedNever();
            payable.Property(p => p.Number).HasMaxLength(Payable.NumberMaxLength);
            payable.Property(p => p.Fee).HasPrecision(12, 2);
            payable.Property(p => p.Expenses).HasPrecision(12, 2);
            payable.Property(p => p.TaxDeducted).HasPrecision(12, 2);
            payable.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
            payable.Property(p => p.Mode).HasConversion<string>().HasMaxLength(20);
            payable.Property(p => p.Reference).HasMaxLength(Payable.ReferenceMaxLength);
            payable.Property(p => p.Version).IsConcurrencyToken();
            payable.Ignore(p => p.SuggestedTax);
            payable.HasIndex(p => p.Number).IsUnique();
            payable.HasIndex(p => p.AuditId).IsUnique();
            payable.HasIndex(p => p.AuditorId);
            payable.HasOne<Audit>().WithMany().HasForeignKey(p => p.AuditId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuditReview>(review =>
        {
            review.ToTable("internal_reviews");
            review.HasKey(r => r.AuditId);
            review.Property(r => r.AuditId).ValueGeneratedNever();

            // Two Reviewers can decide at the same moment. Only the first decision is kept.
            review.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
            review.Property(r => r.Note).HasMaxLength(AuditReview.NoteMaxLength);
            review.Property(r => r.DraftFileName).HasMaxLength(AuditReview.FileNameMaxLength);
            review.Property(r => r.Comments).HasMaxLength(AuditEvent.DetailMaxLength);
            review.HasIndex(r => r.Status);
            review.HasOne<Audit>().WithOne().HasForeignKey<AuditReview>(r => r.AuditId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AllocationSettings>(settings =>
        {
            settings.ToTable("allocation_settings");
            settings.Property(s => s.Id).ValueGeneratedNever();
            settings.Property(s => s.CheckInRadiusMetres).HasDefaultValue(AllocationSettings.DefaultCheckInRadiusMetres);
        });

        modelBuilder.Entity<RemovedAudit>(removed =>
        {
            removed.ToTable("removed_audits");
            removed.HasKey(r => r.ProformaId);
            removed.Property(r => r.ProformaId).ValueGeneratedNever();
            removed.Property(r => r.Number).HasMaxLength(Audit.NumberMaxLength);
        });

        modelBuilder.Entity<NumberCounter>(counter =>
        {
            counter.ToTable("number_counters");
            counter.HasKey(c => new { c.Series, c.Year });
            counter.Property(c => c.Series).HasMaxLength(10);
        });
    }
}
