using Crm.Clients.Application.Abstractions;
using Crm.Clients.Domain.Billing;
using Crm.Clients.Domain.Commercial;
using Crm.Clients.Domain.Companies;
using Crm.Clients.Domain.Enrollments;
using Crm.Clients.Domain.Facilities;
using Crm.Clients.Domain.Leads;
using Crm.Clients.Domain.Privacy;
using Crm.Clients.Domain.Research;
using Microsoft.EntityFrameworkCore;

namespace Crm.Clients.Infrastructure.Persistence;

/// <summary>Leads, companies, their people and documents, and facilities. No other module reads these tables.</summary>
public sealed class ClientsDbContext(DbContextOptions<ClientsDbContext> options) : DbContext(options), IClientsUnitOfWork
{
    public const string Schema = "crm";
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    public DbSet<Lead> Leads => Set<Lead>();

    public DbSet<Company> Companies => Set<Company>();

    public DbSet<Facility> Facilities => Set<Facility>();

    public DbSet<Enrollment> Enrollments => Set<Enrollment>();

    public DbSet<ConsentRecord> Consents => Set<ConsentRecord>();

    public DbSet<DataRequest> DataRequests => Set<DataRequest>();

    public DbSet<ConsentLink> ConsentLinks => Set<ConsentLink>();

    public DbSet<EnrollmentLink> EnrollmentLinks => Set<EnrollmentLink>();

    public DbSet<ResearchFile> ResearchFiles => Set<ResearchFile>();

    public DbSet<BusinessProfile> BusinessProfiles => Set<BusinessProfile>();

    public DbSet<RateCard> RateCards => Set<RateCard>();

    public DbSet<Quotation> Quotations => Set<Quotation>();

    public DbSet<Agreement> Agreements => Set<Agreement>();

    public DbSet<Proforma> Proformas => Set<Proforma>();

    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();

    internal DbSet<EnrollmentCounter> EnrollmentCounters => Set<EnrollmentCounter>();

    internal DbSet<DocumentCounter> DocumentCounters => Set<DocumentCounter>();

    async Task IClientsUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken) =>
        await SaveChangesAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Lead>(lead =>
        {
            lead.ToTable("leads");
            lead.Property(l => l.Id).ValueGeneratedNever();
            lead.Property(l => l.BusinessName).HasMaxLength(Lead.NameMaxLength);
            lead.Property(l => l.SchemeCode).HasMaxLength(20);
            lead.Property(l => l.Source).HasMaxLength(Lead.ShortTextMaxLength);
            lead.Property(l => l.Country).HasMaxLength(Lead.ShortTextMaxLength);
            lead.Property(l => l.City).HasMaxLength(Lead.ShortTextMaxLength);
            lead.Property(l => l.EstimatedValue).HasPrecision(14, 2);
            lead.Property(l => l.ContactName).HasMaxLength(Lead.NameMaxLength);
            lead.Property(l => l.JobTitle).HasMaxLength(Lead.ShortTextMaxLength);
            lead.Property(l => l.Phone).HasMaxLength(30);
            lead.Property(l => l.Email).HasMaxLength(256);
            lead.Property(l => l.Stage).HasConversion<string>().HasMaxLength(20);
            lead.Property(l => l.LostReason).HasMaxLength(Lead.ShortTextMaxLength);
            lead.Property(l => l.Notes).HasMaxLength(Lead.NotesMaxLength);
            lead.Property(l => l.ConsentNoticeVersion).HasMaxLength(20);
            lead.HasIndex(l => l.OwnerId);
            lead.HasIndex(l => l.NextFollowUpOn);
            lead.HasMany(l => l.Activities).WithOne().HasForeignKey(a => a.LeadId).OnDelete(DeleteBehavior.Cascade);
            lead.Navigation(l => l.Activities).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<LeadActivity>(activity =>
        {
            activity.ToTable("lead_activities");
            activity.Property(a => a.Id).ValueGeneratedNever();
            activity.Property(a => a.Type).HasConversion<string>().HasMaxLength(20);
            activity.Property(a => a.Summary).HasMaxLength(LeadActivity.SummaryMaxLength);
        });

        modelBuilder.Entity<Company>(company =>
        {
            company.ToTable("companies");
            company.Property(c => c.Id).ValueGeneratedNever();
            company.Property(c => c.LegalName).HasMaxLength(Company.NameMaxLength);
            company.Property(c => c.TradeName).HasMaxLength(Company.NameMaxLength);
            company.Property(c => c.Relationship).HasConversion<string>().HasMaxLength(20);
            company.Property(c => c.Country).HasMaxLength(100);
            company.Property(c => c.State).HasMaxLength(100);
            company.Property(c => c.City).HasMaxLength(100);
            company.Property(c => c.TaxId).HasMaxLength(Company.TaxIdMaxLength);
            company.Property(c => c.Website).HasMaxLength(300);
            company.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
            company.Property(c => c.DataRegion).HasConversion<string>().HasMaxLength(20);
            company.Property(c => c.Risk).HasConversion<string>().HasMaxLength(20);
            company.HasIndex(c => c.TaxId).IsUnique();
            company.HasMany(c => c.Contacts).WithOne().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Cascade);
            company.HasMany(c => c.KycDocuments).WithOne().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Cascade);
            company.Navigation(c => c.Contacts).UsePropertyAccessMode(PropertyAccessMode.Field);
            company.Navigation(c => c.KycDocuments).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<Contact>(contact =>
        {
            contact.ToTable("contacts");
            contact.Property(c => c.Id).ValueGeneratedNever();
            contact.Property(c => c.FullName).HasMaxLength(200);
            contact.Property(c => c.Role).HasMaxLength(100);
            contact.Property(c => c.Phone).HasMaxLength(30);
            contact.Property(c => c.Email).HasMaxLength(256);
        });

        modelBuilder.Entity<KycDocument>(document =>
        {
            document.ToTable("kyc_documents");
            document.Property(d => d.Id).ValueGeneratedNever();
            document.Property(d => d.Type).HasMaxLength(100);
            document.Property(d => d.ProtectedNumber).HasMaxLength(1000);
            document.Property(d => d.NumberTail).HasMaxLength(4);
            document.Property(d => d.FileName).HasMaxLength(260);
        });

        modelBuilder.Entity<Facility>(facility =>
        {
            facility.ToTable("facilities");
            facility.Property(f => f.Id).ValueGeneratedNever();
            facility.Property(f => f.Name).HasMaxLength(Facility.NameMaxLength);
            facility.Property(f => f.Type).HasMaxLength(100);
            facility.Property(f => f.Products).HasMaxLength(300);
            facility.Property(f => f.Address).HasMaxLength(500);
            facility.Property(f => f.City).HasMaxLength(100);
            facility.Property(f => f.PostalCode).HasMaxLength(20);
            facility.Ignore(f => f.ManDays);
            facility.HasOne<Company>().WithMany().HasForeignKey(f => f.CompanyId).OnDelete(DeleteBehavior.Restrict);

            facility.OwnsMany(f => f.PortalIds, id =>
            {
                id.ToTable("facility_portal_ids");
                id.WithOwner().HasForeignKey("FacilityId");
                id.HasKey("FacilityId", nameof(FacilityPortalId.SchemeCode));
                id.Property(p => p.SchemeCode).HasMaxLength(20);
                id.Property(p => p.Value).HasMaxLength(FacilityPortalId.ValueMaxLength);
                id.HasIndex(p => new { p.SchemeCode, p.Value }).IsUnique();
            });
            facility.Navigation(f => f.PortalIds).UsePropertyAccessMode(PropertyAccessMode.Field);

            facility.OwnsMany(f => f.Blackouts, blackout =>
            {
                blackout.ToTable("facility_blackouts");
                blackout.WithOwner().HasForeignKey("FacilityId");
                blackout.Property<int>("Id");
                blackout.HasKey("Id");
                blackout.Property(b => b.Reason).HasMaxLength(FacilityBlackout.ReasonMaxLength);
            });
            facility.Navigation(f => f.Blackouts).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<Enrollment>(enrollment =>
        {
            enrollment.ToTable("enrollments");
            enrollment.Property(e => e.Id).ValueGeneratedNever();
            enrollment.Property(e => e.Number).HasMaxLength(Enrollment.NumberMaxLength);
            enrollment.Property(e => e.SchemeCode).HasMaxLength(20);
            enrollment.Property(e => e.Source).HasConversion<string>().HasMaxLength(20);
            enrollment.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
            enrollment.Property(e => e.StatusBeforeHold).HasConversion<string>().HasMaxLength(20);
            enrollment.Property(e => e.HoldReason).HasMaxLength(Enrollment.ReasonMaxLength);
            enrollment.Property(e => e.ScopeNotes).HasMaxLength(Enrollment.NotesMaxLength);
            enrollment.Property(e => e.BuyerName).HasMaxLength(Enrollment.BuyerMaxLength);
            enrollment.Ignore(e => e.EffectiveStatus);
            enrollment.Ignore(e => e.IsLocked);
            enrollment.Ignore(e => e.CanBePutOnHold);
            enrollment.HasIndex(e => e.Number).IsUnique();
            enrollment.HasIndex(e => new { e.FacilityId, e.SchemeCode });
            enrollment.HasOne<Company>().WithMany().HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);
            enrollment.HasOne<Company>().WithMany().HasForeignKey(e => e.PayingCompanyId).OnDelete(DeleteBehavior.Restrict);
            enrollment.HasOne<Facility>().WithMany().HasForeignKey(e => e.FacilityId).OnDelete(DeleteBehavior.Restrict);
            enrollment.HasOne<Lead>().WithMany().HasForeignKey(e => e.LeadId).OnDelete(DeleteBehavior.SetNull);
            enrollment.HasMany(e => e.History).WithOne().HasForeignKey(h => h.EnrollmentId).OnDelete(DeleteBehavior.Cascade);
            enrollment.Navigation(e => e.History).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<EnrollmentStatusChange>(change =>
        {
            change.ToTable("enrollment_status_history");
            change.Property(c => c.Id).ValueGeneratedNever();
            change.Property(c => c.From).HasConversion<string>().HasMaxLength(20);
            change.Property(c => c.To).HasConversion<string>().HasMaxLength(20);
            change.Property(c => c.Reason).HasMaxLength(Enrollment.ReasonMaxLength);
        });

        modelBuilder.Entity<ConsentRecord>(consent =>
        {
            consent.ToTable("consents");
            consent.Property(c => c.Id).ValueGeneratedNever();
            consent.Property(c => c.SubjectName).HasMaxLength(ConsentRecord.NameMaxLength);
            consent.Property(c => c.Purpose).HasConversion<string>().HasMaxLength(30);
            consent.Property(c => c.NoticeVersion).HasMaxLength(20);
            consent.Property(c => c.Channel).HasMaxLength(ConsentRecord.ChannelMaxLength);
            consent.Property(c => c.IpAddress).HasMaxLength(64);
            consent.Property(c => c.UserAgent).HasMaxLength(400);
            consent.Property(c => c.WithdrawalNote).HasMaxLength(ConsentRecord.NoteMaxLength);
            consent.HasOne<Company>().WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DataRequest>(request =>
        {
            request.ToTable("data_requests");
            request.Property(r => r.Id).ValueGeneratedNever();
            request.Property(r => r.Number).HasMaxLength(DataRequest.NumberMaxLength);
            request.Property(r => r.Type).HasConversion<string>().HasMaxLength(20);
            request.Property(r => r.PersonName).HasMaxLength(DataRequest.PersonMaxLength);
            request.Property(r => r.Details).HasMaxLength(DataRequest.TextMaxLength);
            request.Property(r => r.Outcome).HasMaxLength(DataRequest.TextMaxLength);
            request.HasIndex(r => r.Number).IsUnique();
            request.HasOne<Company>().WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ConsentLink>(link =>
        {
            link.ToTable("consent_links");
            link.Property(l => l.Id).ValueGeneratedNever();
            link.Property(l => l.TokenHash).HasMaxLength(64);
            link.Property(l => l.SubjectName).HasMaxLength(ConsentRecord.NameMaxLength);
            link.HasIndex(l => l.TokenHash).IsUnique();
            link.HasOne<Company>().WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EnrollmentLink>(link =>
        {
            link.ToTable("enrollment_links");
            link.Property(l => l.Id).ValueGeneratedNever();
            link.Property(l => l.TokenHash).HasMaxLength(64);
            link.Property(l => l.ContactName).HasMaxLength(200);
            link.Property(l => l.Email).HasMaxLength(256);
            link.Property(l => l.SchemeCode).HasMaxLength(20);
            link.HasIndex(l => l.TokenHash).IsUnique();
        });

        modelBuilder.Entity<ResearchFile>(file =>
        {
            file.ToTable("research_files");
            file.Property(f => f.Id).ValueGeneratedNever();
            file.Property(f => f.Number).HasMaxLength(ResearchFile.NumberMaxLength);
            file.Property(f => f.Status).HasConversion<string>().HasMaxLength(20);
            file.Property(f => f.Decision).HasConversion<string>().HasMaxLength(20);
            file.Property(f => f.Conditions).HasMaxLength(ResearchFile.TextMaxLength);
            file.Property(f => f.Reason).HasMaxLength(ResearchFile.ReasonMaxLength);
            file.Property(f => f.ReturnReason).HasMaxLength(ResearchFile.ReasonMaxLength);
            file.Ignore(f => f.ChecksDone);
            file.Ignore(f => f.AllChecksDone);
            file.Ignore(f => f.Risk);
            file.HasIndex(f => f.Number).IsUnique();
            file.HasIndex(f => f.EnrollmentId).IsUnique();
            file.HasOne<Enrollment>().WithMany().HasForeignKey(f => f.EnrollmentId).OnDelete(DeleteBehavior.Restrict);
            file.HasOne<Company>().WithMany().HasForeignKey(f => f.CompanyId).OnDelete(DeleteBehavior.Restrict);
            file.HasMany(f => f.Checks).WithOne().HasForeignKey(c => c.ResearchFileId).OnDelete(DeleteBehavior.Cascade);
            file.Navigation(f => f.Checks).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<ResearchCheck>(check =>
        {
            check.ToTable("research_checks");
            check.Property(c => c.Id).ValueGeneratedNever();
            check.Property(c => c.Category).HasConversion<string>().HasMaxLength(30);
            check.Property(c => c.Source).HasMaxLength(ResearchFile.SourceMaxLength);
            check.Property(c => c.Finding).HasMaxLength(ResearchFile.TextMaxLength);
            check.Property(c => c.Severity).HasConversion<string>().HasMaxLength(10);
            check.Property(c => c.FileName).HasMaxLength(260);
            check.Ignore(c => c.IsDone);
            check.HasIndex(c => new { c.ResearchFileId, c.Category }).IsUnique();
        });

        modelBuilder.Entity<BusinessProfile>(profile =>
        {
            profile.ToTable("business_profile");
            profile.Property(p => p.Id).ValueGeneratedNever();
            profile.Property(p => p.AppName).HasMaxLength(BusinessProfile.AppNameMaxLength).HasDefaultValue(BusinessProfile.DefaultAppName);
            profile.Property(p => p.LogoFileName).HasMaxLength(260);
            profile.Property(p => p.TradingName).HasMaxLength(BusinessProfile.NameMaxLength);
            profile.Property(p => p.LegalName).HasMaxLength(BusinessProfile.NameMaxLength);
            profile.Property(p => p.Gstin).HasMaxLength(BusinessProfile.ShortMaxLength);
            profile.Property(p => p.Pan).HasMaxLength(BusinessProfile.ShortMaxLength);
            profile.Property(p => p.State).HasMaxLength(100);
            profile.Property(p => p.Phone).HasMaxLength(BusinessProfile.ShortMaxLength);
            profile.Property(p => p.Email).HasMaxLength(256);
            profile.Property(p => p.Address).HasMaxLength(BusinessProfile.AddressMaxLength);
            profile.Property(p => p.DiscountLimitPercent).HasPrecision(5, 2);
            profile.Property(p => p.GstRatePercent).HasPrecision(5, 2);
            profile.Property(p => p.SacCode).HasMaxLength(BusinessProfile.ShortMaxLength);
            profile.Property(p => p.LutNumber).HasMaxLength(BusinessProfile.ShortMaxLength);
        });

        modelBuilder.Entity<RateCard>(card =>
        {
            card.ToTable("rate_cards");
            card.Property(c => c.Id).ValueGeneratedNever();
            card.Property(c => c.SchemeCode).HasMaxLength(20);
            card.Property(c => c.Region).HasConversion<string>().HasMaxLength(20);
            card.Property(c => c.Currency).HasMaxLength(3);
            card.Property(c => c.DayRate).HasPrecision(14, 2);
            card.Property(c => c.ReportFee).HasPrecision(14, 2);
            card.Property(c => c.LodgingPerNight).HasPrecision(14, 2);
            card.Property(c => c.PortalFee).HasPrecision(14, 2);
            card.HasIndex(c => new { c.SchemeCode, c.Region });
            card.OwnsMany(c => c.Bands, band =>
            {
                band.ToTable("rate_card_bands");
                band.WithOwner().HasForeignKey("RateCardId");
                band.Property<int>("Id");
                band.HasKey("Id");
            });
            card.Navigation(c => c.Bands).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<Quotation>(quotation =>
        {
            quotation.ToTable("quotations");
            quotation.Property(q => q.Id).ValueGeneratedNever();
            quotation.Property(q => q.Number).HasMaxLength(Quotation.NumberMaxLength);
            quotation.Property(q => q.SchemeCode).HasMaxLength(20);
            quotation.Property(q => q.Currency).HasMaxLength(3);
            quotation.Property(q => q.TaxTreatment).HasConversion<string>().HasMaxLength(20);
            quotation.Property(q => q.TaxRatePercent).HasPrecision(5, 2);
            quotation.Property(q => q.Status).HasConversion<string>().HasMaxLength(20);
            quotation.Property(q => q.DiscountPercent).HasPrecision(5, 2);
            quotation.Property(q => q.DiscountReason).HasMaxLength(Quotation.ReasonMaxLength);
            quotation.Property(q => q.DiscountApproval).HasConversion<string>().HasMaxLength(20);
            quotation.Property(q => q.SentChannel).HasMaxLength(20);
            quotation.Property(q => q.SentTo).HasMaxLength(Quotation.SentToMaxLength);
            quotation.Property(q => q.SentMessage).HasMaxLength(Quotation.NoteMaxLength);
            quotation.Property(q => q.RejectedReason).HasMaxLength(Quotation.ReasonMaxLength);
            quotation.Ignore(q => q.Subtotal);
            quotation.Ignore(q => q.Net);
            quotation.Ignore(q => q.Tax);
            quotation.Ignore(q => q.Total);
            quotation.Ignore(q => q.ManDays);
            quotation.Ignore(q => q.IsOpen);
            quotation.Ignore(q => q.IsLive);
            quotation.HasIndex(q => q.Number).IsUnique();
            quotation.HasIndex(q => q.EnrollmentId);
            quotation.HasIndex(q => q.OwnerId);
            quotation.HasOne<Enrollment>().WithMany().HasForeignKey(q => q.EnrollmentId).OnDelete(DeleteBehavior.Restrict);
            quotation.HasOne<Company>().WithMany().HasForeignKey(q => q.CompanyId).OnDelete(DeleteBehavior.Restrict);
            quotation.HasOne<Facility>().WithMany().HasForeignKey(q => q.FacilityId).OnDelete(DeleteBehavior.Restrict);
            quotation.HasMany(q => q.Lines).WithOne().HasForeignKey(l => l.QuotationId).OnDelete(DeleteBehavior.Cascade);
            quotation.Navigation(q => q.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
            quotation.HasMany(q => q.Revisions).WithOne().HasForeignKey(r => r.QuotationId).OnDelete(DeleteBehavior.Cascade);
            quotation.Navigation(q => q.Revisions).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<QuotationLine>(line =>
        {
            line.ToTable("quotation_lines");
            line.Property(l => l.Id).ValueGeneratedNever();
            line.Property(l => l.Item).HasMaxLength(Quotation.ItemMaxLength);
            line.Property(l => l.Quantity).HasPrecision(9, 2);
            line.Property(l => l.Rate).HasPrecision(14, 2);
            line.Ignore(l => l.Amount);
        });

        modelBuilder.Entity<QuotationRevision>(revision =>
        {
            revision.ToTable("quotation_revisions");
            revision.Property(r => r.Id).ValueGeneratedNever();
            revision.Property(r => r.Note).HasMaxLength(Quotation.NoteMaxLength);
            revision.Property(r => r.NetAmount).HasPrecision(14, 2);
            revision.HasIndex(r => new { r.QuotationId, r.Revision }).IsUnique();
        });

        modelBuilder.Entity<Agreement>(agreement =>
        {
            agreement.ToTable("agreements");
            agreement.Property(a => a.Id).ValueGeneratedNever();
            agreement.Property(a => a.Number).HasMaxLength(Agreement.NumberMaxLength);
            agreement.Property(a => a.Method).HasConversion<string>().HasMaxLength(20);
            agreement.Property(a => a.SignatoryName).HasMaxLength(Agreement.NameMaxLength);
            agreement.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            agreement.Property(a => a.Terms).HasColumnType("jsonb");
            agreement.Property(a => a.SignedByName).HasMaxLength(Agreement.NameMaxLength);
            agreement.Property(a => a.SignedIpAddress).HasMaxLength(64);
            agreement.Property(a => a.SignedUserAgent).HasMaxLength(400);
            agreement.Property(a => a.SignedFileName).HasMaxLength(260);
            agreement.Property(a => a.LinkTokenHash).HasMaxLength(64);
            agreement.HasIndex(a => a.Number).IsUnique();
            agreement.HasIndex(a => a.QuotationId);
            agreement.HasIndex(a => a.LinkTokenHash).IsUnique();
            agreement.HasOne<Quotation>().WithMany().HasForeignKey(a => a.QuotationId).OnDelete(DeleteBehavior.Restrict);
            agreement.HasOne<Company>().WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Proforma>(proforma =>
        {
            proforma.ToTable("proformas");
            proforma.Property(p => p.Id).ValueGeneratedNever();
            proforma.Property(p => p.Number).HasMaxLength(Proforma.NumberMaxLength);
            proforma.Property(p => p.ClientLegalName).HasMaxLength(Proforma.NameMaxLength);
            proforma.Property(p => p.FacilityName).HasMaxLength(Proforma.NameMaxLength);
            proforma.Property(p => p.SchemeName).HasMaxLength(Proforma.NameMaxLength);
            proforma.Property(p => p.Currency).HasMaxLength(3);
            proforma.Property(p => p.TotalAmount).HasPrecision(14, 2);
            proforma.Property(p => p.Amount).HasPrecision(14, 2);
            proforma.Ignore(p => p.Received);
            proforma.Ignore(p => p.AdvanceDue);
            proforma.Ignore(p => p.Outstanding);
            proforma.Ignore(p => p.AdvanceReceived);
            proforma.Ignore(p => p.Clearance);
            proforma.HasIndex(p => p.Number).IsUnique();
            proforma.HasIndex(p => p.AgreementId).IsUnique();
            proforma.HasOne<Agreement>().WithMany().HasForeignKey(p => p.AgreementId).OnDelete(DeleteBehavior.Restrict);
            proforma.HasOne<Quotation>().WithMany().HasForeignKey(p => p.QuotationId).OnDelete(DeleteBehavior.Restrict);
            proforma.HasOne<Company>().WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
            proforma.HasMany(p => p.Payments).WithOne().HasForeignKey(x => x.ProformaId).OnDelete(DeleteBehavior.Restrict);
            proforma.Navigation(p => p.Payments).UsePropertyAccessMode(PropertyAccessMode.Field);
            proforma.HasOne(p => p.Invoice).WithOne().HasForeignKey<TaxInvoice>(i => i.ProformaId).OnDelete(DeleteBehavior.Restrict);
            proforma.HasOne(p => p.Credit).WithOne().HasForeignKey<CreditException>(c => c.ProformaId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Payment>(payment =>
        {
            payment.ToTable("payments");
            payment.Property(p => p.Id).ValueGeneratedNever();
            payment.Property(p => p.Number).HasMaxLength(Proforma.NumberMaxLength);
            payment.Property(p => p.Amount).HasPrecision(14, 2);
            payment.Property(p => p.Currency).HasMaxLength(3);
            payment.Property(p => p.Mode).HasConversion<string>().HasMaxLength(20);
            payment.Property(p => p.Reference).HasMaxLength(Payment.ReferenceMaxLength);
            payment.Property(p => p.BankAccount).HasMaxLength(BankAccount.NameMaxLength);
            payment.Property(p => p.AdviceFileName).HasMaxLength(260);
            payment.HasIndex(p => p.Number).IsUnique();
            payment.HasIndex(p => p.Reference);
            payment.HasIndex(p => p.CompanyId);
        });

        modelBuilder.Entity<CreditException>(credit =>
        {
            credit.ToTable("credit_exceptions");
            credit.Property(c => c.Id).ValueGeneratedNever();
            credit.Property(c => c.Amount).HasPrecision(14, 2);
            credit.Property(c => c.Reason).HasMaxLength(CreditException.ReasonMaxLength);
            credit.Property(c => c.FileName).HasMaxLength(260);
        });

        modelBuilder.Entity<TaxInvoice>(invoice =>
        {
            invoice.ToTable("tax_invoices");
            invoice.Property(i => i.Id).ValueGeneratedNever();
            invoice.Property(i => i.Number).HasMaxLength(TaxInvoice.NumberMaxLength);
            invoice.Property(i => i.Subtotal).HasPrecision(14, 2);
            invoice.Property(i => i.DiscountPercent).HasPrecision(5, 2);
            invoice.Property(i => i.NetAmount).HasPrecision(14, 2);
            invoice.Property(i => i.TaxTreatment).HasMaxLength(20);
            invoice.Property(i => i.TaxRatePercent).HasPrecision(5, 2);
            invoice.Property(i => i.TaxAmount).HasPrecision(14, 2);
            invoice.Property(i => i.TotalAmount).HasPrecision(14, 2);
            invoice.Property(i => i.SacCode).HasMaxLength(BusinessProfile.ShortMaxLength);
            invoice.Property(i => i.LutNumber).HasMaxLength(BusinessProfile.ShortMaxLength);
            invoice.Property(i => i.Irn).HasConversion<string>().HasMaxLength(20);
            invoice.Ignore(i => i.Credited);
            invoice.Ignore(i => i.CreditLimit);
            invoice.HasIndex(i => i.Number).IsUnique();
            invoice.HasMany(i => i.CreditNotes).WithOne().HasForeignKey(c => c.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            invoice.Navigation(i => i.CreditNotes).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<CreditNote>(note =>
        {
            note.ToTable("credit_notes");
            note.Property(c => c.Id).ValueGeneratedNever();
            note.Property(c => c.Number).HasMaxLength(TaxInvoice.NumberMaxLength);
            note.Property(c => c.Amount).HasPrecision(14, 2);
            note.Property(c => c.Reason).HasConversion<string>().HasMaxLength(30);
            note.Property(c => c.Notes).HasMaxLength(CreditNote.NotesMaxLength);
            note.HasIndex(c => c.Number).IsUnique();
        });

        modelBuilder.Entity<BankAccount>(account =>
        {
            account.ToTable("bank_accounts");
            account.Property(a => a.Id).ValueGeneratedNever();
            account.Property(a => a.BankName).HasMaxLength(BankAccount.NameMaxLength);
            account.Property(a => a.AccountName).HasMaxLength(BankAccount.NameMaxLength);
            account.Property(a => a.AccountNumber).HasMaxLength(BankAccount.NumberMaxLength);
            account.Property(a => a.Ifsc).HasMaxLength(BankAccount.CodeMaxLength);
            account.Property(a => a.Swift).HasMaxLength(BankAccount.CodeMaxLength);
            account.Property(a => a.Currency).HasMaxLength(3);
        });

        modelBuilder.Entity<DocumentCounter>(counter =>
        {
            counter.ToTable("document_counters");
            counter.HasKey(c => new { c.Series, c.FinancialYear });
            counter.Property(c => c.Series).HasMaxLength(10);
            counter.Property(c => c.FinancialYear).HasMaxLength(10);
        });

        modelBuilder.Entity<EnrollmentCounter>(counter =>
        {
            counter.ToTable("enrollment_counters");
            counter.HasKey(c => c.Year);
            counter.Property(c => c.Year).ValueGeneratedNever();
        });
    }
}

/// <summary>The last enrollment number given out in a year.</summary>
internal sealed class EnrollmentCounter
{
    public int Year { get; set; }

    public int LastNumber { get; set; }
}

/// <summary>The last number given out in a document series, such as QT or AGR, in a financial year.</summary>
internal sealed class DocumentCounter
{
    public string Series { get; set; } = string.Empty;

    public string FinancialYear { get; set; } = string.Empty;

    public int LastNumber { get; set; }
}
