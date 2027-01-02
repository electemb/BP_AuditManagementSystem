using System.Text.RegularExpressions;
using Crm.Auditors.Contracts;
using Crm.Auditors.Domain;
using FluentValidation;
using FluentValidation.Results;

namespace Crm.Auditors.Application;

internal static class Rules
{
    public const string PhonePattern = @"^\+?[\dX][\dX\s-]{7,19}$";
    public const string EmailPattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";
    public const string PanPattern = "^[A-Z]{5}[0-9]{4}[A-Z]$";
    public const string IfscPattern = "^[A-Za-z]{4}0[A-Za-z0-9]{6}$";
    public const string AccountPattern = @"^\d{9,18}$";

    public static IRuleBuilderOptions<T, string?> Phone<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(phone => !string.IsNullOrWhiteSpace(phone) && Regex.IsMatch(phone.Trim(), PhonePattern))
            .WithMessage("Enter a mobile number like +91 98765 43210.");

    public static IRuleBuilderOptions<T, string?> Email<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(email => !string.IsNullOrWhiteSpace(email) && email.Trim().Length <= 256 && Regex.IsMatch(email.Trim(), EmailPattern))
            .WithMessage("Enter an email address like name@company.com.");

    public static IRuleBuilderOptions<T, string> Reason<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Enter a reason.")
            .MinimumLength(4).WithMessage("Enter a reason of at least 4 characters.")
            .MaximumLength(Auditor.ReasonMaxLength);

    public static bool IsName<TEnum>(string? value)
        where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(value, out var parsed) && Enum.IsDefined(parsed) && !int.TryParse(value, out _);

    /// <summary>The messages by field, in the shape the API returns them.</summary>
    public static Dictionary<string, string[]> ByField(this ValidationResult result) =>
        result.Errors.GroupBy(e => e.PropertyName).ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
}

public sealed class ReasonRequestValidator : AbstractValidator<ReasonRequest>
{
    public ReasonRequestValidator() => RuleFor(x => x.Reason).Reason();
}

public sealed class RevealRequestValidator : AbstractValidator<RevealRequest>
{
    public static readonly string[] Fields = ["phone", "email", "pan", "account"];

    public RevealRequestValidator()
    {
        RuleFor(x => x.Field).Must(field => Fields.Contains(field)).WithMessage("Choose what to show.");
        RuleFor(x => x.Reason).Reason();
    }
}

public sealed class MyContactRequestValidator : AbstractValidator<MyContactRequest>
{
    public MyContactRequestValidator()
    {
        RuleFor(x => x.Phone).Phone();
        RuleFor(x => x.BaseCity).Must(city => AuditorLists.Cities.ContainsKey(city ?? string.Empty)).WithMessage("Choose the base city.");
        RuleFor(x => x.Languages).Must(chosen => chosen is { Count: > 0 } && chosen.All(AuditorLists.Languages.Contains))
            .WithMessage("Choose at least one language.");
    }
}

public sealed class MyConflictRequestValidator : AbstractValidator<MyConflictRequest>
{
    public MyConflictRequestValidator()
    {
        RuleFor(x => x.CompanyId).NotEmpty().WithMessage("Choose the company.");
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Describe the connection.").MaximumLength(Auditor.ReasonMaxLength);
    }
}

public sealed class AvailabilityRequestValidator : AbstractValidator<AvailabilityRequest>
{
    public AvailabilityRequestValidator()
    {
        RuleFor(x => x.Kind).Must(Rules.IsName<AvailabilityKind>).WithMessage("Choose leave or availability.");
        RuleFor(x => x.Label).Must(label => AuditorLists.LeaveTypes.Contains(label ?? string.Empty)).WithMessage("Choose the type of leave.")
            .When(x => x.Kind == nameof(AvailabilityKind.Leave));
        RuleFor(x => x.From).NotNull().WithMessage("Choose the first day.");
        RuleFor(x => x.To).NotNull().WithMessage("Choose the last day.");
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).WithMessage("The last day cannot be before the first.")
            .When(x => x.From is not null && x.To is not null);
    }
}

public sealed class QualificationLineValidator : AbstractValidator<QualificationLine>
{
    public QualificationLineValidator()
    {
        RuleFor(x => x.SchemeCode).NotEmpty().WithMessage("Choose a scheme.");
        RuleFor(x => x.RegistrationNumber).NotEmpty().WithMessage("Enter the registration number.")
            .MaximumLength(Qualification.RegistrationMaxLength);
        RuleFor(x => x.ValidFrom).NotNull().WithMessage("Choose the start date.");
        RuleFor(x => x.ValidTo).NotNull().WithMessage("Choose the end date.");
        RuleFor(x => x.ValidTo).GreaterThan(x => x.ValidFrom).WithMessage("This must be after the start date.")
            .When(x => x.ValidFrom is not null && x.ValidTo is not null);
    }
}

public sealed class CvLineValidator : AbstractValidator<CvLine>
{
    public CvLineValidator()
    {
        RuleFor(x => x.Kind).Must(Rules.IsName<CvKind>).WithMessage("Choose what this entry is.");
        RuleFor(x => x.Title).NotEmpty().WithMessage(x => x.Kind switch
            {
                nameof(CvKind.Education) => "Enter the course and subject.",
                nameof(CvKind.Training) => "Enter the training.",
                nameof(CvKind.Certification) => "Enter the certification.",
                _ => "Enter the designation.",
            })
            .MaximumLength(CvEntry.TextMaxLength);
        RuleFor(x => x.Organisation).NotEmpty().WithMessage(x => x.Kind switch
            {
                nameof(CvKind.Education) => "Enter the college or university.",
                nameof(CvKind.Training) => "Enter who gave the training.",
                nameof(CvKind.Certification) => "Enter who issued it.",
                _ => "Enter the organisation.",
            })
            .MaximumLength(CvEntry.TextMaxLength);
        RuleFor(x => x.Reference).MaximumLength(Auditor.ShortTextMaxLength);
        RuleFor(x => x.Notes).MaximumLength(CvEntry.NotesMaxLength);

        When(x => x.Kind == nameof(CvKind.Education), () =>
        {
            RuleFor(x => x.Level).Must(level => AuditorLists.EducationLevels.Contains(level ?? string.Empty)).WithMessage("Choose the level.");
            // The service checks the year against today, which a validator does not know.
            RuleFor(x => x.Year).NotNull().WithMessage("Enter the year passed.")
                .GreaterThanOrEqualTo(CvEntry.FirstYear).WithMessage($"Enter a year from {CvEntry.FirstYear} onwards.");
        }).Otherwise(() =>
        {
            RuleFor(x => x.From).NotNull().WithMessage(x => x.Kind switch
            {
                nameof(CvKind.Training) => "Choose the day it was completed.",
                nameof(CvKind.Certification) => "Choose the day it was issued.",
                _ => "Choose the first day.",
            });
            RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).WithMessage("The end date is before the start date.")
                .When(x => x.From is not null && x.To is not null);
            RuleFor(x => x.Hours).InclusiveBetween(0, 10_000).WithMessage("Enter the hours, from 0 to 10,000.");
        });
    }
}

public sealed class PastAuditRequestValidator : AbstractValidator<PastAuditRequest>
{
    public PastAuditRequestValidator()
    {
        RuleFor(x => x.Client).NotEmpty().WithMessage("Enter the client and place.").MaximumLength(CvEntry.TextMaxLength);
        RuleFor(x => x.SchemeCode).NotEmpty().WithMessage("Choose a scheme.");
        RuleFor(x => x.AuditedOn).NotNull().WithMessage("Choose the audit date.");
        RuleFor(x => x.ManDays).NotNull().WithMessage("Enter the man-days.")
            .InclusiveBetween(1, 365).WithMessage("Enter the man-days, from 1 to 365.");
        RuleFor(x => x.Role).Must(role => PastAudit.Roles.Contains(role ?? string.Empty)).WithMessage("Choose the role.");
    }
}

public sealed class PublishConductRequestValidator : AbstractValidator<PublishConductRequest>
{
    public PublishConductRequestValidator()
    {
        RuleFor(x => x.Version).NotEmpty().WithMessage("Enter the version.").MaximumLength(CodeOfConduct.VersionMaxLength);
        RuleFor(x => x.Sections).NotEmpty().WithMessage("Add at least one row.");
        RuleForEach(x => x.Sections).ChildRules(section =>
        {
            section.RuleFor(s => s.Heading).NotEmpty().WithMessage("Enter the heading.").MaximumLength(CodeOfConduct.HeadingMaxLength);
            section.RuleFor(s => s.Text).NotEmpty().WithMessage("Enter the text.").MaximumLength(CodeOfConduct.TextMaxLength);
        });
    }
}

public sealed class AcceptConductRequestValidator : AbstractValidator<AcceptConductRequest>
{
    public AcceptConductRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Type your full name.");
        RuleFor(x => x.Agreed).Equal(true).WithMessage("Tick this to accept.");
    }
}

internal static class CvLines
{
    /// <summary>Only for a line that has passed validation.</summary>
    public static CvDetails ToDetails(this CvLine line) => new(
        Enum.Parse<CvKind>(line.Kind!), line.Title!, line.Organisation!, line.Level, line.Reference, line.Year, line.From, line.To, line.Hours,
        line.Notes);
}

public sealed class AuditorRequestValidator : AbstractValidator<AuditorRequest>
{
    public AuditorRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Enter the full name.").MaximumLength(Auditor.NameMaxLength);
        RuleFor(x => x.Employment).Must(Rules.IsName<EmploymentType>).WithMessage("Choose the employment type.");
        When(x => x.Employment == nameof(EmploymentType.Contract), () =>
        {
            RuleFor(x => x.ContractFrom).NotNull().WithMessage("Choose the first day of the contract.");
            RuleFor(x => x.ContractTo).NotNull().WithMessage("Choose the last day of the contract.");
            RuleFor(x => x.ContractTo).GreaterThanOrEqualTo(x => x.ContractFrom).WithMessage("The last day cannot be before the first.")
                .When(x => x.ContractFrom is not null && x.ContractTo is not null);
        });
        RuleFor(x => x.BaseCity).Must(city => AuditorLists.Cities.ContainsKey(city ?? string.Empty)).WithMessage("Choose the base city.");
        RuleFor(x => x.Phone).Phone();
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Languages).Must(chosen => Within(chosen, AuditorLists.Languages)).WithMessage("Choose at least one language.");
        RuleFor(x => x.Regions).Must(chosen => Within(chosen, AuditorLists.Regions)).WithMessage("Choose at least one region.");
        RuleFor(x => x.Qualifications).NotEmpty().WithMessage("Add at least one qualification.");
        RuleForEach(x => x.Qualifications).SetValidator(new QualificationLineValidator());
        RuleFor(x => x.Cv).Must(cv => cv?.Any(line => line.Kind == nameof(CvKind.Education)) == true).WithMessage("Add at least one row.")
            .OverridePropertyName("Education");
        RuleForEach(x => x.Cv).SetValidator(new CvLineValidator());
        RuleFor(x => x.Rate).NotNull().WithMessage("Enter the rate.")
            .InclusiveBetween(1, 1_000_000).WithMessage("Enter a rate from 1 to 10,00,000.")
            .Must(rate => rate is null || decimal.Round(rate.Value, 2) == rate).WithMessage("Enter the rate with up to 2 decimal places.");
        RuleForEach(x => x.Conflicts).ChildRules(conflict =>
        {
            conflict.RuleFor(c => c.CompanyId).NotEmpty().WithMessage("Choose a company.");
            conflict.RuleFor(c => c.Reason).NotEmpty().WithMessage("Enter the reason.").MaximumLength(Auditor.ReasonMaxLength);
        });

        When(x => x.Employment is nameof(EmploymentType.Freelancer) or nameof(EmploymentType.Contract), () =>
        {
            RuleFor(x => x.FeeBasis).Must(Rules.IsName<FeeBasis>).WithMessage("Choose the fee basis.");
            RuleFor(x => x.RateValidTo).GreaterThanOrEqualTo(x => x.RateValidFrom).WithMessage("The last day cannot be before the first.")
                .When(x => x.RateValidFrom is not null && x.RateValidTo is not null);
            RuleFor(x => x.Pan).Must(pan => string.IsNullOrWhiteSpace(pan) || Regex.IsMatch(pan.Trim().ToUpperInvariant(), Rules.PanPattern))
                .WithMessage("A PAN has 10 characters, like AABCN4821K.");
            // Whether bank details are needed depends on what is on file, so the service asks for them.
            RuleFor(x => x.BankName).MaximumLength(Auditor.ShortTextMaxLength);
            RuleFor(x => x.Ifsc).Matches(Rules.IfscPattern).WithMessage("Enter an IFSC like SBIN0001234.").When(x => !string.IsNullOrWhiteSpace(x.Ifsc));
            RuleFor(x => x.AccountNumber).Must(number => string.IsNullOrWhiteSpace(number) || Regex.IsMatch(number.Trim(), Rules.AccountPattern))
                .WithMessage("An account number has 9 to 18 digits.");
        });
    }

    private static bool Within(IReadOnlyList<string>? chosen, IReadOnlyList<string> allowed) =>
        chosen is { Count: > 0 } && chosen.All(allowed.Contains);
}

public sealed class AuditFirmRequestValidator : AbstractValidator<AuditFirmRequest>
{
    public AuditFirmRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Enter the firm name.").MaximumLength(AuditFirm.NameMaxLength);
        RuleFor(x => x.City).NotEmpty().WithMessage("Enter the city.").MaximumLength(AuditFirm.ShortTextMaxLength);
        RuleFor(x => x.TaxId).NotEmpty().WithMessage("Enter the GSTIN or tax ID.").MaximumLength(AuditFirm.TaxIdMaxLength);
        RuleFor(x => x.ContactName).NotEmpty().WithMessage("Enter the contact name.").MaximumLength(AuditFirm.NameMaxLength);
        RuleFor(x => x.Phone).Phone();
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Status).Must(Rules.IsName<FirmStatus>).WithMessage("Choose the status.");
        RuleFor(x => x.ContractFrom).NotNull().WithMessage("Choose the first day of the contract.");
        RuleFor(x => x.ContractTo).NotNull().WithMessage("Choose the last day of the contract.");
        RuleFor(x => x.ContractTo).GreaterThanOrEqualTo(x => x.ContractFrom).WithMessage("The last day cannot be before the first.")
            .When(x => x.ContractFrom is not null && x.ContractTo is not null);
    }
}
