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

public sealed class AuditorRequestValidator : AbstractValidator<AuditorRequest>
{
    public AuditorRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Enter the full name.").MaximumLength(Auditor.NameMaxLength);
        RuleFor(x => x.Type).Must(Rules.IsName<AuditorType>).WithMessage("Choose the engagement type.");
        RuleFor(x => x.BaseCity).Must(city => AuditorLists.Cities.ContainsKey(city ?? string.Empty)).WithMessage("Choose the base city.");
        RuleFor(x => x.Phone).Phone();
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Languages).Must(chosen => Within(chosen, AuditorLists.Languages)).WithMessage("Choose at least one language.");
        RuleFor(x => x.Regions).Must(chosen => Within(chosen, AuditorLists.Regions)).WithMessage("Choose at least one region.");
        RuleFor(x => x.Qualifications).NotEmpty().WithMessage("Add at least one qualification.");
        RuleForEach(x => x.Qualifications).SetValidator(new QualificationLineValidator());
        RuleFor(x => x.Rate).NotNull().WithMessage("Enter the rate.")
            .InclusiveBetween(1, 1_000_000).WithMessage("Enter a rate from 1 to 10,00,000.")
            .Must(rate => rate is null || decimal.Round(rate.Value, 2) == rate).WithMessage("Enter the rate with up to 2 decimal places.");
        RuleForEach(x => x.Conflicts).ChildRules(conflict =>
        {
            conflict.RuleFor(c => c.CompanyId).NotEmpty().WithMessage("Choose a company.");
            conflict.RuleFor(c => c.Reason).NotEmpty().WithMessage("Enter the reason.").MaximumLength(Auditor.ReasonMaxLength);
        });

        When(x => x.Type == nameof(AuditorType.External), () =>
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
