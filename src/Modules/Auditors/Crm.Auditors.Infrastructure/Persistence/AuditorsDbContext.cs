using Crm.Auditors.Application.Abstractions;
using Crm.Auditors.Domain;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Crm.Auditors.Infrastructure.Persistence;

/// <summary>The auditor pool and audit firms. No other module reads these tables.</summary>
public sealed class AuditorsDbContext(DbContextOptions<AuditorsDbContext> options) : DbContext(options), IAuditorsUnitOfWork
{
    public const string Schema = "auditors";
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public DbSet<Auditor> Auditors => Set<Auditor>();

    public DbSet<AuditFirm> AuditFirms => Set<AuditFirm>();

    public DbSet<CodeOfConduct> CodesOfConduct => Set<CodeOfConduct>();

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
            auditor.Property(a => a.Employment).HasConversion<string>().HasMaxLength(20);
            auditor.Property(a => a.ConductVersion).HasMaxLength(CodeOfConduct.VersionMaxLength);
            auditor.Ignore(a => a.Type);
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
            auditor.HasMany(a => a.Cv).WithOne().HasForeignKey(e => e.AuditorId).OnDelete(DeleteBehavior.Cascade);
            auditor.HasMany(a => a.PastAudits).WithOne().HasForeignKey(p => p.AuditorId).OnDelete(DeleteBehavior.Cascade);
            auditor.Navigation(a => a.Availability).UsePropertyAccessMode(PropertyAccessMode.Field);
            auditor.Navigation(a => a.Cv).UsePropertyAccessMode(PropertyAccessMode.Field);
            auditor.Navigation(a => a.PastAudits).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<CvEntry>(entry =>
        {
            entry.ToTable("cv_entries");
            entry.Property(e => e.Id).ValueGeneratedNever();
            entry.Property(e => e.Kind).HasConversion<string>().HasMaxLength(20);
            entry.Property(e => e.Title).HasMaxLength(CvEntry.TextMaxLength);
            entry.Property(e => e.Organisation).HasMaxLength(CvEntry.TextMaxLength);
            entry.Property(e => e.Level).HasMaxLength(Auditor.ShortTextMaxLength);
            entry.Property(e => e.Reference).HasMaxLength(Auditor.ShortTextMaxLength);
            entry.Property(e => e.Hours).HasPrecision(7, 1);
            entry.Property(e => e.Notes).HasMaxLength(CvEntry.NotesMaxLength);
            entry.Property(e => e.FileName).HasMaxLength(260);
        });

        modelBuilder.Entity<PastAudit>(past =>
        {
            past.ToTable("past_audits");
            past.Property(p => p.Id).ValueGeneratedNever();
            past.Property(p => p.Client).HasMaxLength(CvEntry.TextMaxLength);
            past.Property(p => p.SchemeCode).HasMaxLength(20);
            past.Property(p => p.Role).HasMaxLength(Auditor.ShortTextMaxLength);
            past.Property(p => p.ProofFileName).HasMaxLength(260);
        });

        modelBuilder.Entity<CodeOfConduct>(conduct =>
        {
            conduct.ToTable("codes_of_conduct");
            conduct.Property(c => c.Id).ValueGeneratedNever();
            conduct.Property(c => c.Version).HasMaxLength(CodeOfConduct.VersionMaxLength);
            conduct.Property(c => c.Sections).HasColumnType("jsonb").HasConversion(
                sections => JsonSerializer.Serialize(sections, JsonSerializerOptions.Default),
                json => JsonSerializer.Deserialize<List<ConductSection>>(json, JsonSerializerOptions.Default) ?? new List<ConductSection>(),
                new ValueComparer<List<ConductSection>>(
                    (a, b) => a!.SequenceEqual(b!),
                    sections => sections.Aggregate(0, (hash, section) => HashCode.Combine(hash, section)),
                    sections => sections.ToList()));
            conduct.HasIndex(c => c.Version).IsUnique();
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
