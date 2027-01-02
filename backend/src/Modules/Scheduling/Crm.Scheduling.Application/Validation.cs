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

public sealed class RescheduleRequestValidator : AbstractValidator<RescheduleRequest>
{
    public RescheduleRequestValidator()
    {
        RuleFor(x => x.Dates).NotNull().WithMessage("Choose the new dates.");

        // The names of the date fields stay as they are on the form, without the name of the group.
        RuleFor(x => x.Dates!).SetValidator(new SetDatesRequestValidator()).OverridePropertyName(string.Empty).When(x => x.Dates is not null);
        RuleFor(x => x.RequestedBy).Must(by => AuditEvent.RescheduledBy.Contains(by)).WithMessage("Choose who asked for the change.");
        RuleFor(x => x.Charge).Fee();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Enter a reason.")
            .MinimumLength(4).WithMessage("Enter a reason of at least 4 characters.")
            .MaximumLength(AuditEvent.DetailMaxLength);
    }
}

public sealed class CancelAuditRequestValidator : AbstractValidator<CancelAuditRequest>
{
    public CancelAuditRequestValidator()
    {
        RuleFor(x => x.RequestedBy).Must(by => AuditEvent.CancelledBy.Contains(by)).WithMessage("Choose who cancelled.");
        RuleFor(x => x.Charge).Fee();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Enter a reason.")
            .MinimumLength(4).WithMessage("Enter a reason of at least 4 characters.")
            .MaximumLength(AuditEvent.DetailMaxLength);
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
        RuleFor(x => x.CheckInRadiusMetres)
            .Must(metres => metres is null or (>= AllocationSettings.MinCheckInRadiusMetres and <= AllocationSettings.MaxCheckInRadiusMetres))
            .WithMessage($"Enter metres from {AllocationSettings.MinCheckInRadiusMetres} to {AllocationSettings.MaxCheckInRadiusMetres}.");
    }
}

public sealed class ManualVisitRequestValidator : AbstractValidator<ManualVisitRequest>
{
    public ManualVisitRequestValidator()
    {
        RuleFor(x => x.Date).NotNull().WithMessage("Choose the arrival date.");
        RuleFor(x => x.Time).Must(time => TimeOnly.TryParseExact(time, "HH:mm", out _)).WithMessage("Choose the arrival time.");
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Enter how you confirmed the auditor is on site.")
            .MinimumLength(4).WithMessage("Enter a reason of at least 4 characters.")
            .MaximumLength(Visit.ReasonMaxLength);
    }
}

public sealed class PositionRequestValidator : AbstractValidator<PositionRequest>
{
    public PositionRequestValidator()
    {
        RuleFor(x => x.Latitude).NotNull().InclusiveBetween(-90, 90).WithMessage("Share your location to continue.");
        RuleFor(x => x.Longitude).NotNull().InclusiveBetween(-180, 180).WithMessage("Share your location to continue.");
    }
}

public sealed class ExpenseRequestValidator : AbstractValidator<ExpenseRequest>
{
    public ExpenseRequestValidator()
    {
        RuleFor(x => x.AuditId).NotEmpty().WithMessage("Choose the audit.");
        RuleFor(x => x.Type).Must(Rules.IsName<ExpenseType>).WithMessage("Choose the type.");
        When(x => x.Type == nameof(ExpenseType.Travel), () =>
        {
            RuleFor(x => x.From).NotEmpty().WithMessage("Enter where you travelled from.").MaximumLength(Expense.PlaceMaxLength);
            RuleFor(x => x.To).NotEmpty().WithMessage("Enter where you travelled to.").MaximumLength(Expense.PlaceMaxLength);
            RuleFor(x => x.Kilometres).Must(km => km is null or (>= 0 and <= Expense.MaxKilometres)).WithMessage("Enter a distance from 0 to 20,000 km.");
        });
        RuleFor(x => x.SpentOn).NotNull().WithMessage("Choose the date.");
        RuleFor(x => x.Amount).NotNull().WithMessage("Enter the amount.");
        RuleFor(x => x.Amount).Must(amount => amount is null or (>= 1 and <= Expense.MaxAmount)).WithMessage("Enter an amount from 1 to 10,00,000.");
        RuleFor(x => x.Description).NotEmpty().WithMessage("Enter a description.").MaximumLength(Expense.DescriptionMaxLength);
    }
}

public sealed class ApproveExpensesRequestValidator : AbstractValidator<ApproveExpensesRequest>
{
    public ApproveExpensesRequestValidator() =>
        RuleFor(x => x.Ids).Must(ids => ids is { Count: > 0 and <= 500 }).WithMessage("Choose the expenses to approve.");
}

public sealed class PortalReferenceRequestValidator : AbstractValidator<PortalReferenceRequest>
{
    public PortalReferenceRequestValidator()
    {
        RuleFor(x => x.Reference).NotEmpty().WithMessage("Enter the reference.").MaximumLength(PortalRecord.ReferenceMaxLength);
        RuleFor(x => x.Link).Must(PortalRecord.IsLink).WithMessage("Enter a web address that starts with https://, without a password in it.")
            .MaximumLength(PortalRecord.LinkMaxLength);
    }
}

public sealed class PortalStageRequestValidator : AbstractValidator<PortalStageRequest>
{
    public PortalStageRequestValidator()
    {
        RuleFor(x => x.Stage).NotNull().WithMessage("Choose the stage.");
        RuleFor(x => x.ReachedOn).NotNull().WithMessage("Choose the date.");
    }
}

public sealed class PortalSubmissionRequestValidator : AbstractValidator<PortalSubmissionRequest>
{
    /// <summary>Leaves room for the reference and the date in front of the note.</summary>
    public const int NoteMaxLength = 300;

    public PortalSubmissionRequestValidator()
    {
        RuleFor(x => x.SubmittedOn).NotNull().WithMessage("Choose the date.");
        RuleFor(x => x.Note).MaximumLength(NoteMaxLength);
    }
}

public sealed class ReleaseReportRequestValidator : AbstractValidator<ReleaseReportRequest>
{
    public ReleaseReportRequestValidator()
    {
        RuleFor(x => x.Method).Must(Rules.IsName<ReleaseMethod>).WithMessage("Choose how the client gets the report.");
        RuleFor(x => x.PublishedOn).NotNull().WithMessage("Choose the date.");
    }
}

public sealed class FindingRequestValidator : AbstractValidator<FindingRequest>
{
    public FindingRequestValidator()
    {
        RuleFor(x => x.Reference).NotEmpty().WithMessage("Enter the portal reference.").MaximumLength(Finding.ReferenceMaxLength);
        RuleFor(x => x.Title).NotEmpty().WithMessage("Enter a short title.")
            .MaximumLength(Finding.TitleMaxLength).WithMessage($"Keep the title to {Finding.TitleMaxLength} characters.");
        RuleFor(x => x.Severity).NotEmpty().WithMessage("Choose the severity.");
        RuleFor(x => x.DueOn).NotNull().WithMessage("Choose the due date.");
    }
}

public sealed class FindingStatusRequestValidator : AbstractValidator<FindingStatusRequest>
{
    public FindingStatusRequestValidator() => RuleFor(x => x.Status).Must(Rules.IsName<FindingStatus>).WithMessage("Choose the status.");
}

public sealed class FindingIdsRequestValidator : AbstractValidator<FindingIdsRequest>
{
    public const int MaxIds = 200;

    public FindingIdsRequestValidator() =>
        RuleFor(x => x.Ids).NotEmpty().WithMessage("Choose at least one finding.")
            .Must(ids => ids is null || ids.Count <= MaxIds).WithMessage($"Choose {MaxIds} findings at most.");
}

public sealed class SendReviewRequestValidator : AbstractValidator<SendReviewRequest>
{
    public SendReviewRequestValidator()
    {
        RuleFor(x => x.ReviewerId).NotEmpty().WithMessage("Choose the Reviewer.");
        RuleFor(x => x.Note).MaximumLength(AuditReview.NoteMaxLength);
    }
}

public sealed class ApproveReviewRequestValidator : AbstractValidator<ApproveReviewRequest>
{
    public ApproveReviewRequestValidator() => RuleFor(x => x.Comments).MaximumLength(AuditEvent.DetailMaxLength);
}

public sealed class PayableIdsRequestValidator : AbstractValidator<PayableIdsRequest>
{
    public PayableIdsRequestValidator() =>
        RuleFor(x => x.Ids).Must(ids => ids is { Count: > 0 and <= 500 }).WithMessage("Choose the payables to approve.");
}

public sealed class RecordPayoutRequestValidator : AbstractValidator<RecordPayoutRequest>
{
    public RecordPayoutRequestValidator()
    {
        RuleFor(x => x.TaxDeducted).GreaterThanOrEqualTo(0).WithMessage("The tax cannot be less than zero.")
            .PrecisionScale(12, 2, true).WithMessage("Use at most two decimals.");
        RuleFor(x => x.PaidOn).NotNull().WithMessage("Enter the date.");
        RuleFor(x => x.Mode).Must(mode => Enum.GetNames<PayoutMode>().Contains(mode)).WithMessage("Choose how it was paid.");
        RuleFor(x => x.Reference).NotEmpty().WithMessage("Enter the UTR or reference.").MaximumLength(Payable.ReferenceMaxLength);
    }
}
