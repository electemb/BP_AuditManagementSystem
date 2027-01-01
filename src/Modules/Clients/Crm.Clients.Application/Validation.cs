using Crm.Clients.Contracts;
using Crm.Clients.Domain.Billing;
using Crm.Clients.Domain.Commercial;
using Crm.Clients.Domain.Companies;
using Crm.Clients.Domain.Facilities;
using Crm.Clients.Domain.Leads;
using FluentValidation;

namespace Crm.Clients.Application;

// Shape checks only. Rules that need the database live in the services.

internal static class Rules
{
    public const string PhonePattern = @"^\+?[\dX][\dX\s-]{7,19}$";
    public const string GstinPattern = "^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$";
    public const string PanPattern = "^[A-Z]{5}[0-9]{4}[A-Z]$";
    public const string WebsitePattern = @"^(https?://)?[\w-]+(\.[\w-]+)+([/?#].*)?$";
    public const int ReasonMinLength = 4;

    public static IRuleBuilderOptions<T, string> Phone<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(phone => !string.IsNullOrWhiteSpace(phone) && System.Text.RegularExpressions.Regex.IsMatch(phone.Trim(), PhonePattern))
            .WithMessage("Enter a mobile number like +91 98765 43210.");

    /// <summary>Optional. Accepts the masked form so an unchanged value can be sent back.</summary>
    public static IRuleBuilderOptions<T, string?> OptionalEmail<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(256)
            .Must(email => string.IsNullOrWhiteSpace(email) || System.Text.RegularExpressions.Regex.IsMatch(email.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            .WithMessage("Enter an email address like name@company.com.");

    public static IRuleBuilderOptions<T, string> Reason<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Enter a reason.")
            .MinimumLength(ReasonMinLength).WithMessage("Enter a reason of at least 4 characters.")
            .MaximumLength(500);

    public static bool IsName<TEnum>(string? value)
        where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(value, out var parsed) && Enum.IsDefined(parsed) && !int.TryParse(value, out _);
}

public sealed class LeadRequestValidator : AbstractValidator<LeadRequest>
{
    public LeadRequestValidator()
    {
        RuleFor(x => x.BusinessName).NotEmpty().WithMessage("Enter the business name.").MaximumLength(Lead.NameMaxLength);
        RuleFor(x => x.SchemeCode).NotEmpty().WithMessage("Choose a scheme.").MaximumLength(20);
        RuleFor(x => x.Source).NotEmpty().WithMessage("Choose a source.").MaximumLength(Lead.ShortTextMaxLength);
        RuleFor(x => x.Country).NotEmpty().WithMessage("Choose a country.").MaximumLength(Lead.ShortTextMaxLength);
        RuleFor(x => x.City).NotEmpty().WithMessage("Enter the city.").MaximumLength(Lead.ShortTextMaxLength);
        RuleFor(x => x.OwnerId).NotEmpty().WithMessage("Choose an owner.");
        RuleFor(x => x.Workers).GreaterThan(0).WithMessage("Enter a number of workers above 0.");
        RuleFor(x => x.EstimatedValue).GreaterThanOrEqualTo(0).WithMessage("Enter an amount of 0 or more.");
        RuleFor(x => x.ContactName).NotEmpty().WithMessage("Enter the contact name.").MaximumLength(Lead.NameMaxLength);
        RuleFor(x => x.JobTitle).MaximumLength(Lead.ShortTextMaxLength);
        RuleFor(x => x.Phone).Phone();
        RuleFor(x => x.Email).OptionalEmail();
        RuleFor(x => x.Stage).Must(Rules.IsName<LeadStage>).WithMessage("Choose a stage.");
        RuleFor(x => x.LostReason).NotEmpty().WithMessage("Choose why the lead was lost.")
            .MaximumLength(Lead.ShortTextMaxLength)
            .When(x => x.Stage == nameof(LeadStage.Lost));
        RuleFor(x => x.NextFollowUpOn).NotNull().WithMessage("Choose the next follow-up date.")
            .When(x => x.Stage is not (nameof(LeadStage.Lost) or nameof(LeadStage.Converted)));
        RuleFor(x => x.Notes).MaximumLength(Lead.NotesMaxLength);
    }
}

public sealed class LogActivityRequestValidator : AbstractValidator<LogActivityRequest>
{
    public LogActivityRequestValidator()
    {
        RuleFor(x => x.Type).Must(Rules.IsName<LeadActivityType>).WithMessage("Choose call, meeting or note.");
        RuleFor(x => x.Summary).NotEmpty().WithMessage("Say what happened.").MaximumLength(LeadActivity.SummaryMaxLength);
        RuleFor(x => x.Stage)
            .Must(stage => stage is nameof(LeadStage.New) or nameof(LeadStage.Contacted) or nameof(LeadStage.Qualified))
            .WithMessage("Choose New, Contacted or Qualified.")
            .When(x => !string.IsNullOrEmpty(x.Stage));
    }
}

public sealed class MoveLeadRequestValidator : AbstractValidator<MoveLeadRequest>
{
    public MoveLeadRequestValidator()
    {
        RuleFor(x => x.Stage).Must(Rules.IsName<LeadStage>).WithMessage("Choose a stage.");
        RuleFor(x => x.LostReason).MaximumLength(Lead.ShortTextMaxLength);
    }
}

public sealed class AssignLeadsRequestValidator : AbstractValidator<AssignLeadsRequest>
{
    public AssignLeadsRequestValidator()
    {
        RuleFor(x => x.LeadIds).NotEmpty().WithMessage("Choose at least one lead.");
        RuleFor(x => x.OwnerId).NotEmpty().WithMessage("Choose an owner.");
    }
}

public sealed class RevealRequestValidator : AbstractValidator<RevealRequest>
{
    public RevealRequestValidator()
    {
        RuleFor(x => x.Field).Must(field => field is "phone" or "email").WithMessage("Choose phone or email.");
        RuleFor(x => x.Reason).Reason();
    }
}

public sealed class ReasonRequestValidator : AbstractValidator<ReasonRequest>
{
    public ReasonRequestValidator() => RuleFor(x => x.Reason).Reason();
}

public sealed class CompanyRequestValidator : AbstractValidator<CompanyRequest>
{
    public CompanyRequestValidator()
    {
        RuleFor(x => x.LegalName).NotEmpty().WithMessage("Enter the legal name.").MaximumLength(Company.NameMaxLength);
        RuleFor(x => x.TradeName).NotEmpty().WithMessage("Enter the trade name.").MaximumLength(Company.NameMaxLength);
        RuleFor(x => x.Relationship).Must(Rules.IsName<CompanyRelationship>).WithMessage("Choose the relationship.");
        RuleFor(x => x.Country).NotEmpty().WithMessage("Choose a country.").MaximumLength(100);
        RuleFor(x => x.State).MaximumLength(100);
        RuleFor(x => x.State).NotEmpty().WithMessage("Choose a state.").When(x => x.Country == Company.India);
        RuleFor(x => x.City).NotEmpty().WithMessage("Enter the city.").MaximumLength(100);
        RuleFor(x => x.OwnerId).NotEmpty().WithMessage("Choose an account owner.");
        RuleFor(x => x.TaxId).NotEmpty().WithMessage("Enter the GSTIN or tax ID.").MaximumLength(Company.TaxIdMaxLength);
        RuleFor(x => x.TaxId)
            .Must(taxId => System.Text.RegularExpressions.Regex.IsMatch(taxId!.Trim().ToUpperInvariant(), Rules.GstinPattern))
            .WithMessage("A GSTIN has 15 characters, like 33AABCN4821K1Z6.")
            .When(x => x.Country == Company.India && !string.IsNullOrWhiteSpace(x.TaxId));
        RuleFor(x => x.Website).MaximumLength(300)
            .Matches(Rules.WebsitePattern).WithMessage("Enter a web address like www.company.com.")
            .When(x => !string.IsNullOrWhiteSpace(x.Website));
        RuleFor(x => x.Status).Must(Rules.IsName<CompanyStatus>).WithMessage("Choose a status.");
        RuleFor(x => x.DataRegion).Must(Rules.IsName<DataRegion>).WithMessage("Choose a data region.");
    }
}

public sealed class ContactRequestValidator : AbstractValidator<ContactRequest>
{
    public ContactRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Enter the full name.").MaximumLength(200);
        RuleFor(x => x.Role).NotEmpty().WithMessage("Choose a role.").MaximumLength(100);
        RuleFor(x => x.Phone).Phone();
        RuleFor(x => x.Email).Cascade(CascadeMode.Stop).NotEmpty().WithMessage("Enter an email address.").OptionalEmail();
    }
}

public sealed class FacilityRequestValidator : AbstractValidator<FacilityRequest>
{
    public FacilityRequestValidator()
        : this(requireCompany: true)
    {
    }

    /// <param name="requireCompany">False inside an enrollment application, where the company may not exist yet.</param>
    internal FacilityRequestValidator(bool requireCompany)
    {
        RuleFor(x => x.CompanyId).NotEmpty().WithMessage("Choose a company.").When(_ => requireCompany);
        RuleFor(x => x.Name).NotEmpty().WithMessage("Enter the facility name.").MaximumLength(Facility.NameMaxLength);
        RuleFor(x => x.Type).NotEmpty().WithMessage("Choose a facility type.").MaximumLength(100);
        RuleFor(x => x.Products).NotEmpty().WithMessage("Enter the products.").MaximumLength(300);
        RuleFor(x => x.Processes).NotEmpty().WithMessage("Choose at least one process.");
        RuleFor(x => x.Workers).GreaterThanOrEqualTo(1).WithMessage("Enter the number of workers, 1 or more.");
        RuleFor(x => x.Address).NotEmpty().WithMessage("Enter the address.").MaximumLength(500);
        RuleFor(x => x.City).NotEmpty().WithMessage("Enter the city.").MaximumLength(100);
        RuleFor(x => x.PostalCode).NotEmpty().WithMessage("Enter the PIN or postal code.").MaximumLength(20);
        RuleFor(x => x.Latitude).Cascade(CascadeMode.Stop).NotNull().WithMessage("Enter the latitude.")
            .InclusiveBetween(-90, 90).WithMessage("Latitude is between -90 and 90.");
        RuleFor(x => x.Longitude).Cascade(CascadeMode.Stop).NotNull().WithMessage("Enter the longitude.")
            .InclusiveBetween(-180, 180).WithMessage("Longitude is between -180 and 180.");
        RuleForEach(x => x.PortalIds).ChildRules(id =>
        {
            id.RuleFor(p => p.SchemeCode).NotEmpty().MaximumLength(20);
            id.RuleFor(p => p.Value).MaximumLength(FacilityPortalId.ValueMaxLength);
        });
        RuleForEach(x => x.Blackouts).ChildRules(blackout =>
        {
            blackout.RuleFor(b => b.EndsOn).GreaterThanOrEqualTo(b => b.StartsOn).WithMessage("The end date is before the start date.");
            blackout.RuleFor(b => b.Reason).MaximumLength(FacilityBlackout.ReasonMaxLength);
        });
    }
}

public sealed class EnrollmentApplicationRequestValidator : AbstractValidator<EnrollmentApplicationRequest>
{
    public EnrollmentApplicationRequestValidator()
    {
        RuleFor(x => x.CompanyId).NotEmpty().WithMessage("Choose a company.").When(x => x.Company is null);
        RuleFor(x => x.Company!).SetValidator(new CompanyRequestValidator()).When(x => x.Company is not null);
        RuleFor(x => x.Company!.EuTransferAllowed).Equal(true)
            .WithMessage("This client cannot be enrolled without transfer permission.")
            .When(x => x.Company is not null && ClientLists.EuCountries.Contains(x.Company.Country));

        RuleFor(x => x.FacilityId).NotEmpty().WithMessage("Choose a facility.").When(x => x.Facility is null);
        RuleFor(x => x.Facility!).SetValidator(new FacilityRequestValidator(requireCompany: false)).When(x => x.Facility is not null);

        RuleFor(x => x.Consent).NotNull().WithMessage("Record consent before entering personal details.");
        When(x => x.Consent is not null, () =>
        {
            RuleFor(x => x.Consent!.GivenBy).NotEmpty().WithMessage("Enter who gave consent.")
                .MaximumLength(Domain.Enrollments.ConsentRecord.NameMaxLength);
            RuleFor(x => x.Consent!.Channel).Must(channel => ClientLists.ConsentChannels.Contains(channel))
                .WithMessage("Choose how consent was given.");
            RuleFor(x => x.Consent!.AuditServices).Equal(true).WithMessage("This consent is needed to continue.");
        });

        RuleFor(x => x.Contacts).NotEmpty().WithMessage("Add at least one contact.").When(x => x.Company is not null);
        RuleForEach(x => x.Contacts).SetValidator(new ContactRequestValidator());

        RuleForEach(x => x.Documents).ChildRules(document =>
        {
            document.RuleFor(d => d.Type).MaximumLength(100);
            document.RuleFor(d => d.Number).MaximumLength(60);
            document.RuleFor(d => d.FileKey).MaximumLength(40);
        });

        RuleFor(x => x.SchemeCode).NotEmpty().WithMessage("Choose a scheme.").MaximumLength(20);
        RuleFor(x => x.PreferredTo).GreaterThanOrEqualTo(x => x.PreferredFrom)
            .WithMessage("The end of the preferred period is before its start.")
            .When(x => x.PreferredFrom.HasValue && x.PreferredTo.HasValue);
        RuleFor(x => x.ScopeNotes).MaximumLength(Domain.Enrollments.Enrollment.NotesMaxLength);
    }
}

public sealed class EnrollmentUpdateRequestValidator : AbstractValidator<EnrollmentUpdateRequest>
{
    public EnrollmentUpdateRequestValidator()
    {
        RuleFor(x => x.FacilityId).NotEmpty().WithMessage("Choose a facility.");
        RuleFor(x => x.SchemeCode).NotEmpty().WithMessage("Choose a scheme.").MaximumLength(20);
        RuleFor(x => x.PayingCompanyId).NotEmpty().WithMessage("Choose the paying party.");
        RuleFor(x => x.OwnerId).NotEmpty().WithMessage("Choose an owner.");
        RuleFor(x => x.Source).Must(Rules.IsName<Domain.Enrollments.EnrollmentSource>).WithMessage("Choose where it came from.");
        RuleFor(x => x.ScopeNotes).MaximumLength(Domain.Enrollments.Enrollment.NotesMaxLength);
    }
}

public sealed class CreateEnrollmentLinkRequestValidator : AbstractValidator<CreateEnrollmentLinkRequest>
{
    public CreateEnrollmentLinkRequestValidator()
    {
        RuleFor(x => x.ContactName).NotEmpty().WithMessage("Enter the contact name.").MaximumLength(200);
        RuleFor(x => x.Email).Cascade(CascadeMode.Stop).NotEmpty().WithMessage("Enter an email address.").OptionalEmail();
        RuleFor(x => x.SchemeCode).NotEmpty().WithMessage("Choose a scheme.").MaximumLength(20);
        RuleFor(x => x.ExpiresInDays).Must(days => Domain.Enrollments.EnrollmentLink.AllowedLifetimesInDays.Contains(days))
            .WithMessage("Choose 3, 7 or 14 days.");
    }
}

public sealed class ResearchDecisionRequestValidator : AbstractValidator<ResearchDecisionRequest>
{
    public ResearchDecisionRequestValidator()
    {
        RuleFor(x => x.Decision).Must(Rules.IsName<Domain.Research.ResearchDecision>).WithMessage("Choose Go, Go with conditions or No-go.");
        RuleFor(x => x.Conditions).NotEmpty().WithMessage("Enter the conditions.")
            .When(x => x.Decision == nameof(Domain.Research.ResearchDecision.GoWithConditions));
        RuleFor(x => x.Conditions).MaximumLength(Domain.Research.ResearchFile.TextMaxLength);
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Enter the reason.")
            .When(x => x.Decision == nameof(Domain.Research.ResearchDecision.NoGo));
        RuleFor(x => x.Reason).MaximumLength(Domain.Research.ResearchFile.ReasonMaxLength);
    }
}

public sealed class BusinessProfileRequestValidator : AbstractValidator<BusinessProfileRequest>
{
    public BusinessProfileRequestValidator()
    {
        RuleFor(x => x.TradingName).NotEmpty().WithMessage("Enter the trading name.").MaximumLength(BusinessProfile.NameMaxLength);
        RuleFor(x => x.LegalName).NotEmpty().WithMessage("Enter the legal name.").MaximumLength(BusinessProfile.NameMaxLength);
        RuleFor(x => x.Gstin).Must(v => !string.IsNullOrWhiteSpace(v) && System.Text.RegularExpressions.Regex.IsMatch(v.Trim().ToUpperInvariant(), Rules.GstinPattern))
            .WithMessage("Enter a 15-character GSTIN like 33AAKCK7310M1Z4.");
        RuleFor(x => x.Pan).Must(v => !string.IsNullOrWhiteSpace(v) && System.Text.RegularExpressions.Regex.IsMatch(v.Trim().ToUpperInvariant(), Rules.PanPattern))
            .WithMessage("Enter a 10-character PAN like AAKCK7310M.");
        RuleFor(x => x.State).Must(ClientLists.IndianStates.Contains).WithMessage("Choose a state.");
        RuleFor(x => x.Phone).Phone();
        RuleFor(x => x.Email).NotEmpty().WithMessage("Enter the billing email.").OptionalEmail();
        RuleFor(x => x.Address).NotEmpty().WithMessage("Enter the address.").MaximumLength(BusinessProfile.AddressMaxLength);
        RuleFor(x => x.AdvancePercent).InclusiveBetween(0, 100).WithMessage("Enter a percentage from 0 to 100.");
        RuleFor(x => x.DiscountLimitPercent).InclusiveBetween(0, 100).WithMessage("Enter a percentage from 0 to 100.");
        RuleFor(x => x.GstRatePercent).InclusiveBetween(0, 100).WithMessage("Enter a percentage from 0 to 100.");
        RuleFor(x => x.SacCode).NotEmpty().WithMessage("Enter the SAC code.").MaximumLength(BusinessProfile.ShortMaxLength);
        RuleFor(x => x.LutNumber).NotEmpty().WithMessage("Enter the LUT number.").MaximumLength(BusinessProfile.ShortMaxLength);
    }
}

public sealed class RateCardRequestValidator : AbstractValidator<RateCardRequest>
{
    public RateCardRequestValidator()
    {
        RuleFor(x => x.SchemeCode).NotEmpty().WithMessage("Choose a scheme.").MaximumLength(20);
        RuleFor(x => x.Region).Must(Rules.IsName<RateRegion>).WithMessage("Choose a region.");
        RuleFor(x => x.DayRate).GreaterThanOrEqualTo(1).WithMessage("Enter a rate of 1 or more.");
        RuleFor(x => x.ReportFee).GreaterThanOrEqualTo(0).WithMessage("Enter an amount of 0 or more.");
        RuleFor(x => x.LodgingPerNight).GreaterThanOrEqualTo(0).WithMessage("Enter an amount of 0 or more.");
        RuleFor(x => x.PortalFee).GreaterThanOrEqualTo(0).WithMessage("Enter an amount of 0 or more.");
        RuleFor(x => x.ValidFrom).NotNull().WithMessage("Choose the first day this rate card applies.");
        RuleFor(x => x.ValidTo).NotNull().WithMessage("Choose the last day this rate card applies.")
            .GreaterThanOrEqualTo(x => x.ValidFrom).WithMessage("The last day cannot be before the first day.")
            .When(x => x.ValidFrom is not null, ApplyConditionTo.CurrentValidator);
        RuleFor(x => x.Bands).NotEmpty().WithMessage("Add at least one size band.")
            .Must(bands => bands is null || bands.Select(b => b.WorkersUpTo).Distinct().Count() == bands.Count)
            .WithMessage("Each size band needs a different number of workers.");
        RuleForEach(x => x.Bands).ChildRules(band =>
        {
            band.RuleFor(b => b.WorkersUpTo).InclusiveBetween(1, RateCard.OpenEndedWorkers).WithMessage("Enter a number of workers from 1 to 99,999.");
            band.RuleFor(b => b.ManDays).InclusiveBetween(1, 60).WithMessage("Enter man-days from 1 to 60.");
        });
    }
}

public sealed class QuotationRequestValidator : AbstractValidator<QuotationRequest>
{
    public QuotationRequestValidator()
    {
        RuleFor(x => x.QuotedOn).NotNull().WithMessage("Choose the quotation date.");
        RuleFor(x => x.ValidUntil).NotNull().WithMessage("Choose the date the quotation is valid until.")
            .GreaterThanOrEqualTo(x => x.QuotedOn).WithMessage("Valid until cannot be before the quotation date.")
            .When(x => x.QuotedOn is not null, ApplyConditionTo.CurrentValidator);
        RuleFor(x => x.Lines).NotEmpty().WithMessage("Add at least one fee.");
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.Item).NotEmpty().WithMessage("Enter the item.").MaximumLength(Quotation.ItemMaxLength);
            line.RuleFor(l => l.Quantity).InclusiveBetween(0, 9999).WithMessage("Enter a quantity from 0 to 9,999.");
            line.RuleFor(l => l.Rate).InclusiveBetween(0, 99_999_999).WithMessage("Enter a rate of 0 or more.");
        });
        RuleFor(x => x.DiscountPercent).InclusiveBetween(0, Quotation.MaxDiscountPercent)
            .WithMessage("Enter a discount from 0 to 50.");
        RuleFor(x => x.DiscountReason).NotEmpty().WithMessage("Enter the reason for the discount.")
            .MaximumLength(Quotation.ReasonMaxLength)
            .When(x => x.DiscountPercent > 0);
        RuleFor(x => x.Note).MaximumLength(Quotation.NoteMaxLength);
    }
}

public sealed class SendQuotationRequestValidator : AbstractValidator<SendQuotationRequest>
{
    public static readonly string[] Channels = ["Email", "WhatsApp"];

    public SendQuotationRequestValidator()
    {
        RuleFor(x => x.ContactIds).NotEmpty().WithMessage("Choose at least one contact.");
        RuleFor(x => x.Channel).Must(Channels.Contains).WithMessage("Choose a channel.");
        RuleFor(x => x.Message).MaximumLength(Quotation.NoteMaxLength);
    }
}

public sealed class ClientSignatureRequestValidator : AbstractValidator<ClientSignatureRequest>
{
    public ClientSignatureRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Type your full name to sign.")
            .MinimumLength(3).WithMessage("Type your full name to sign.")
            .MaximumLength(Agreement.NameMaxLength);
        RuleFor(x => x.HasAuthority).Equal(true).WithMessage("Confirm that you have authority to sign.");
    }
}

public sealed class BankAccountRequestValidator : AbstractValidator<BankAccountRequest>
{
    public BankAccountRequestValidator()
    {
        RuleFor(x => x.BankName).NotEmpty().WithMessage("Enter the bank and branch.").MaximumLength(BankAccount.NameMaxLength);
        RuleFor(x => x.AccountName).NotEmpty().WithMessage("Enter the name on the account.").MaximumLength(BankAccount.NameMaxLength);
        RuleFor(x => x.AccountNumber).NotEmpty().WithMessage("Enter the account number.")
            .Matches("^[0-9A-Za-z]{6,34}$").WithMessage("Enter 6 to 34 letters and digits, with no spaces.");
        RuleFor(x => x.Currency).Must(c => c is Currencies.Rupee or Currencies.Dollar).WithMessage("Choose the currency.");
        RuleFor(x => x.Ifsc).NotEmpty().WithMessage("Enter the IFSC.")
            .Matches("^[A-Za-z]{4}0[A-Za-z0-9]{6}$").WithMessage("Enter an IFSC like SBIN0001234.")
            .When(x => x.Currency == Currencies.Rupee);
        RuleFor(x => x.Swift).NotEmpty().WithMessage("Enter the SWIFT code.")
            .Matches("^[A-Za-z0-9]{8}([A-Za-z0-9]{3})?$").WithMessage("Enter a SWIFT code of 8 or 11 characters.")
            .When(x => x.Currency == Currencies.Dollar);
        RuleFor(x => x.Swift).Matches("^[A-Za-z0-9]{8}([A-Za-z0-9]{3})?$").WithMessage("Enter a SWIFT code of 8 or 11 characters.")
            .When(x => x.Currency == Currencies.Rupee && !string.IsNullOrWhiteSpace(x.Swift));
    }
}

public sealed class AdvanceRequestValidator : AbstractValidator<AdvanceRequest>
{
    public AdvanceRequestValidator()
    {
        RuleFor(x => x.AdvancePercent).InclusiveBetween(Proforma.MinAdvancePercent, 100).WithMessage("Enter a percentage from 1 to 100.");
        RuleFor(x => x.DueOn).NotNull().WithMessage("Choose the due date.");
    }
}

public sealed class CreditNoteRequestValidator : AbstractValidator<CreditNoteRequest>
{
    public CreditNoteRequestValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("Enter the amount, with tax.")
            .Must(amount => decimal.Round(amount, 2) == amount).WithMessage("Enter the amount, with tax.");
        RuleFor(x => x.IssuedOn).NotNull().WithMessage("Choose the date.");
        RuleFor(x => x.Reason).Must(Rules.IsName<CreditNoteReason>).WithMessage("Choose the reason.");
        RuleFor(x => x.Notes).MaximumLength(CreditNote.NotesMaxLength);
    }
}
