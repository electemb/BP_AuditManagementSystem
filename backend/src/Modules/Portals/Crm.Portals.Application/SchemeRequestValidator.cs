using Crm.Portals.Contracts;
using Crm.Portals.Domain;
using FluentValidation;

namespace Crm.Portals.Application;

public sealed class SchemeRequestValidator : AbstractValidator<SchemeRequest>
{
    public const int MaxDays = 365;
    public const int MaxRows = 12;

    public SchemeRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Enter the name of the scheme.").MaximumLength(Scheme.NameMaxLength);
        RuleFor(x => x.PortalName).NotEmpty().WithMessage("Enter the name of the portal.").MaximumLength(Scheme.NameMaxLength);
        RuleFor(x => x.PortalUrl).Must(Scheme.IsWebAddress).WithMessage("Enter a web address that starts with https://.").MaximumLength(Scheme.UrlMaxLength);
        RuleFor(x => x.FacilityIdLabel).NotEmpty().WithMessage("Enter what the portal calls it.").MaximumLength(Scheme.NameMaxLength);
        RuleFor(x => x.Qualification).NotEmpty().WithMessage("Enter the qualification.").MaximumLength(Scheme.QualificationMaxLength);
        RuleFor(x => x.Status).Must(s => Enum.GetNames<SchemeStatus>().Contains(s)).WithMessage("Choose the status.");
        RuleFor(x => x.LateAfterDays).NotNull().WithMessage("Enter the number of days.").InclusiveBetween(1, MaxDays).WithMessage($"Enter 1 to {MaxDays} days.");

        RuleFor(x => x.Severities).NotEmpty().WithMessage("Add at least one severity.")
            .Must(rows => rows is null || rows.Count <= MaxRows).WithMessage($"Keep it to {MaxRows} severities.")
            .Must(rows => NoneTwice(rows?.Select(r => r.Name))).WithMessage("Each severity needs a name of its own.");
        RuleForEach(x => x.Severities).ChildRules(row =>
        {
            row.RuleFor(r => r.Name).NotEmpty().WithMessage("Enter the severity.").MaximumLength(Scheme.SeverityMaxLength);
            row.RuleFor(r => r.Days).NotNull().WithMessage("Enter the days.").InclusiveBetween(1, MaxDays).WithMessage($"Enter 1 to {MaxDays} days.");
        });

        // The submission takes an audit to the last stage but one, and the release to the last.
        RuleFor(x => x.Stages).Must(rows => rows?.Count >= 2).WithMessage("Add at least two stages. The last one is the published report.")
            .Must(rows => rows is null || rows.Count <= MaxRows).WithMessage($"Keep it to {MaxRows} stages.")
            .Must(rows => NoneTwice(rows)).WithMessage("Each stage needs a name of its own.");
        RuleForEach(x => x.Stages).NotEmpty().WithMessage("Enter the stage.").MaximumLength(Scheme.StageMaxLength);
    }

    private static bool NoneTwice(IEnumerable<string?>? names)
    {
        var given = (names ?? []).Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!.Trim()).ToList();
        return given.Distinct(StringComparer.OrdinalIgnoreCase).Count() == given.Count;
    }
}
