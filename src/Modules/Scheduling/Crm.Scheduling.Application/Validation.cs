using Crm.Scheduling.Contracts;
using Crm.Scheduling.Domain;
using FluentValidation;

namespace Crm.Scheduling.Application;

internal static class Rules
{
    public const decimal MaxFee = 10_000_000m;

    public static bool IsName<TEnum>(string? value)
        where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(value, out var parsed) && Enum.IsDefined(parsed) && !int.TryParse(value, out _);

    public static IRuleBuilderOptions<T, decimal?> Fee<T>(this IRuleBuilder<T, decimal?> rule) =>
        rule.Must(fee => fee is null or (>= 0 and <= MaxFee)).WithMessage("Enter a fee from 0 to 1,00,00,000.");
}

public sealed class ReasonRequestValidator : AbstractValidator<ReasonRequest>
{
    public ReasonRequestValidator() =>
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Enter a reason.")
            .MinimumLength(4).WithMessage("Enter a reason of at least 4 characters.")
            .MaximumLength(Offer.ReasonMaxLength);
}

public sealed class SetDatesRequestValidator : AbstractValidator<SetDatesRequest>
{
    public SetDatesRequestValidator()
    {
        RuleFor(x => x.Communication).Must(Rules.IsName<CommunicationType>).WithMessage("Select how the client is told.");
        RuleFor(x => x.FirstDay).NotNull().WithMessage("Choose the first day on site.");
        When(x => x.Communication is nameof(CommunicationType.SemiAnnounced) or nameof(CommunicationType.Unannounced), () =>
        {
            RuleFor(x => x.WindowFrom).NotNull().WithMessage("Choose the first day of the date range.");
            RuleFor(x => x.WindowTo).NotNull().WithMessage("Choose the last day of the date range.");
            RuleFor(x => x.WindowTo).Must((x, to) => to is null || x.WindowFrom is null || to >= x.WindowFrom)
                .WithMessage("The last day cannot be before the first.");
            RuleFor(x => x.FirstDay)
                .Must((x, day) => day is null || x.WindowFrom is null || x.WindowTo is null || (day >= x.WindowFrom && day <= x.WindowTo))
                .WithMessage("Choose a day inside the date range.");
        });
    }
}

public sealed class SendOfferRequestValidator : AbstractValidator<SendOfferRequest>
{
    public SendOfferRequestValidator()
    {
        RuleFor(x => x.AuditorId).NotEmpty().WithMessage("Choose an auditor.");
        RuleFor(x => x.Fee).Fee();
        RuleFor(x => x.ExpiresInHours).InclusiveBetween(1, AllocationSettings.MaxOfferExpiryHours).WithMessage("Choose how long the offer stays open.");
        RuleFor(x => x.Channels).Must(channels => channels is { Count: > 0 } && channels.All(Offer.SendChannels.Contains))
            .WithMessage("Choose at least one way to send the offer.");
        RuleFor(x => x.Note).MaximumLength(Offer.NoteMaxLength);
    }
}

public sealed class MyAcceptRequestValidator : AbstractValidator<MyAcceptRequest>
{
    public MyAcceptRequestValidator()
    {
        RuleFor(x => x.Conflict).NotNull().WithMessage("Tell us whether you have a conflict.");
        RuleFor(x => x.ConflictDetails).NotEmpty().WithMessage("Describe the conflict.").MaximumLength(Offer.ReasonMaxLength).When(x => x.Conflict == true);
        RuleFor(x => x.Agreed).Equal(true).When(x => x.Conflict == false).WithMessage("Confirm to accept.");
    }
}

public sealed class MyDeclineRequestValidator : AbstractValidator<MyDeclineRequest>
{
    /// <summary>Leaves room for the reason in front of the details.</summary>
    public const int DetailsMaxLength = 400;

    public MyDeclineRequestValidator()
    {
        RuleFor(x => x.Reason).Must(reason => Offer.DeclineReasons.Contains(reason)).WithMessage("Choose the reason.");
        RuleFor(x => x.Details).NotEmpty().WithMessage("Enter the details.").When(x => Offer.ReasonsNeedingDetails.Contains(x.Reason));
        RuleFor(x => x.Details).MaximumLength(DetailsMaxLength);
    }
}

public sealed class AllocationSettingsRequestValidator : AbstractValidator<AllocationSettingsRequest>
{
    public AllocationSettingsRequestValidator()
    {
        RuleFor(x => x.RotationMonths).InclusiveBetween(0, AllocationSettings.MaxRotationMonths)
            .WithMessage($"Enter months from 0 to {AllocationSettings.MaxRotationMonths}.");
        RuleFor(x => x.OfferExpiryHours).InclusiveBetween(1, AllocationSettings.MaxOfferExpiryHours)
            .WithMessage($"Enter hours from 1 to {AllocationSettings.MaxOfferExpiryHours}.");
    }
}
