using System.Globalization;
using Crm.Administration.Contracts;
using Crm.Administration.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;
using FluentValidation;

namespace Crm.Administration.Application;

/// <summary>Settings of the nightly job.</summary>
public sealed class RetentionOptions
{
    public const string SectionName = "Retention";

    /// <summary>Off until the periods are confirmed with legal counsel, because what is removed cannot be brought back.</summary>
    public bool Enabled { get; init; }
}

/// <summary>How long each kind of record is kept (SRS NFR-PII-06).</summary>
public sealed class RetentionService(IAdministrationRepository repository, RetentionOptions options, IAuditTrail audit)
{
    public async Task<RetentionListResponse> ListAsync(CancellationToken cancellationToken) =>
        new([.. (await repository.ListPoliciesAsync(cancellationToken)).Select(ToResponse)], options.Enabled);

    public async Task<Result<RetentionPolicyResponse>> ChangeAsync(Guid id, RetentionPolicyRequest request, CancellationToken cancellationToken)
    {
        if ((await repository.ListPoliciesAsync(cancellationToken)).SingleOrDefault(p => p.Id == id) is not { } policy)
        {
            return AdministrationErrors.PolicyNotFound;
        }

        var action = Enum.Parse<RetentionAction>(request.Action!);
        if (!RetentionPolicy.ActionsFor(policy.Kind).Contains(action))
        {
            return AdministrationErrors.Field("retention.action", "action", "This kind of record can only be deleted.");
        }

        var was = Text(policy);
        policy.Change(request.KeepFor!.Value, Enum.Parse<RetentionUnit>(request.Unit!), action);
        await repository.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Update", "Retention", RetentionPolicy.NameOf(policy.Kind), policy.Id, $"Retention changed from {was} to {Text(policy)}."), cancellationToken);
        return ToResponse(policy);
    }

    private static string Text(RetentionPolicy p) =>
        $"{p.KeepFor.ToString(CultureInfo.InvariantCulture)} {p.Unit.ToString().ToLowerInvariant()}, then {p.Action.ToString().ToLowerInvariant()}";

    private static RetentionPolicyResponse ToResponse(RetentionPolicy p) => new(
        p.Id, p.Kind.ToString(), p.KeepFor, p.Unit.ToString(), p.Action.ToString(),
        [.. RetentionPolicy.ActionsFor(p.Kind).Select(a => a.ToString())], p.LastRunOn, p.LastRemoved);
}

public sealed class RetentionPolicyRequestValidator : AbstractValidator<RetentionPolicyRequest>
{
    public RetentionPolicyRequestValidator()
    {
        RuleFor(x => x.KeepFor).NotNull().WithMessage("Enter the period.")
            .InclusiveBetween(1, RetentionPolicy.MaxKeepFor).WithMessage($"Enter a whole number from 1 to {RetentionPolicy.MaxKeepFor}.");
        RuleFor(x => x.Unit).Must(unit => Enum.GetNames<RetentionUnit>().Contains(unit)).WithMessage("Choose months or years.");
        RuleFor(x => x.Action).Must(action => Enum.GetNames<RetentionAction>().Contains(action)).WithMessage("Choose what happens when the period ends.");
    }
}
