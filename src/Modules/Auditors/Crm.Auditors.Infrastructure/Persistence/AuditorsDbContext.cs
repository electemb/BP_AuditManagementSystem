using Crm.Auditors.Application.Abstractions;
using Crm.Auditors.Domain;
using Microsoft.EntityFrameworkCore;

namespace Crm.Auditors.Infrastructure.Persistence;

/// <summary>The auditor pool and audit firms. No other module reads these tables.</summary>
public sealed class AuditorsDbContext(DbContextOptions<AuditorsDbContext> options) : DbContext(options), IAuditorsUnitOfWork
{
    public const string Schema = "auditors";
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public DbSet<Auditor> Auditors => Set<Auditor>();

    public DbSet<AuditFirm> AuditFirms => Set<AuditFirm>();

    async Task IAuditorsUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken) =>
        await SaveChangesAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<AuditFirm>(firm =>
        {
            firm.ToTable("audit_firms");
            firm.Property(f => f.Id).ValueGeneratedNever();
            firm.Property(f => f.Name).HasMaxLength(AuditFirm.NameMaxLength);
            firm.Property(f => f.City).HasMaxLength(AuditFirm.ShortTextMaxLength);
            firm.Property(f => f.TaxId).HasMaxLength(AuditFirm.TaxIdMaxLength);
            firm.Property(f => f.ContactName).HasMaxLength(AuditFirm.NameMaxLength);
            firm.Property(f => f.Phone).HasMaxLength(30);
            firm.Property(f => f.Email).HasMaxLength(256);
            firm.Property(f => f.Status).HasConversion<string>().HasMaxLength(20);
            firm.Property(f => f.ContractFileName).HasMaxLength(260);
            firm.HasIndex(f => f.Name).IsUnique();
        });

        modelBuilder.Entity<Auditor>(auditor =>
        {
            auditor.ToTable("auditors");
            auditor.Property(a => a.Id).ValueGeneratedNever();
            auditor.Property(a => a.FullName).HasMaxLength(Auditor.NameMaxLength);
            auditor.Property(a => a.Type).HasConversion<string>().HasMaxLength(20);
            auditor.Property(a => a.BaseCity).HasMaxLength(Auditor.ShortTextMaxLength);
            auditor.Property(a => a.Phone).HasMaxLength(30);
            auditor.Property(a => a.Email).HasMaxLength(256);
            auditor.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            auditor.Property(a => a.FeeBasis).HasConversion<string>().HasMaxLength(20);
            auditor.Property(a => a.Rate).HasPrecision(12, 2);
            auditor.Property(a => a.ProtectedPan).HasMaxLength(1000);
            auditor.Property(a => a.PanTail).HasMaxLength(4);
            auditor.Property(a => a.IdFileName).HasMaxLength(260);
            auditor.Property(a => a.BankName).HasMaxLength(Auditor.ShortTextMaxLength);
            auditor.Property(a => a.Ifsc).HasMaxLength(11);
            auditor.Property(a => a.ProtectedAccountNumber).HasMaxLength(1000);
            auditor.Property(a => a.AccountTail).HasMaxLength(4);
            auditor.Property(a => a.EndReason).HasMaxLength(Auditor.ReasonMaxLength);
            auditor.Ignore(a => a.IsExternal);
            auditor.Ignore(a => a.HasBank);
            auditor.Ignore(a => a.OnboardingComplete);
            auditor.HasIndex(a => a.Email).IsUnique();
            auditor.HasIndex(a => a.UserId);
            auditor.HasOne<AuditFirm>().WithMany().HasForeignKey(a => a.FirmId).OnDelete(DeleteBehavior.Restrict);
            auditor.HasMany(a => a.Qualifications).WithOne().HasForeignKey(q => q.AuditorId).OnDelete(DeleteBehavior.Cascade);
            auditor.HasMany(a => a.Conflicts).WithOne().HasForeignKey(c => c.AuditorId).OnDelete(DeleteBehavior.Cascade);
            auditor.HasMany(a => a.Availability).WithOne().HasForeignKey(p => p.AuditorId).OnDelete(DeleteBehavior.Cascade);
            auditor.Navigation(a => a.Qualifications).UsePropertyAccessMode(PropertyAccessMode.Field);
            auditor.Navigation(a => a.Conflicts).UsePropertyAccessMode(PropertyAccessMode.Field);
            auditor.Navigation(a => a.Availability).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<Qualification>(qualification =>
        {
            qualification.ToTable("qualifications");
            qualification.Property(q => q.Id).ValueGeneratedNever();
            qualification.Property(q => q.SchemeCode).HasMaxLength(20);
            qualification.Property(q => q.RegistrationNumber).HasMaxLength(Qualification.RegistrationMaxLength);
            qualification.Property(q => q.ProofFileName).HasMaxLength(260);
            qualification.HasIndex(q => new { q.SchemeCode, q.ValidTo });
        });

        modelBuilder.Entity<ConflictDeclaration>(conflict =>
        {
            conflict.ToTable("conflict_declarations");
            conflict.Property(c => c.Id).ValueGeneratedNever();
            conflict.Property(c => c.Reason).HasMaxLength(Auditor.ReasonMaxLength);
            conflict.HasIndex(c => c.CompanyId);
        });

        modelBuilder.Entity<AvailabilityPeriod>(period =>
        {
            period.ToTable("availability_periods");
            period.Property(p => p.Id).ValueGeneratedNever();
            period.Property(p => p.Kind).HasConversion<string>().HasMaxLength(20);
            period.Property(p => p.Label).HasMaxLength(Auditor.ShortTextMaxLength);
        });
    }
}
