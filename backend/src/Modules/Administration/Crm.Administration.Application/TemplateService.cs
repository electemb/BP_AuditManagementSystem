using Crm.Administration.Contracts;
using Crm.Administration.Domain;
using Crm.Identity.Contracts;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;
using FluentValidation;

namespace Crm.Administration.Application;

/// <summary>The wording and the channels of the messages people get (SRS section 3.13).</summary>
public sealed class TemplateService(IAdministrationRepository repository, AdministrationAccess access, IAuditTrail audit)
{
    private const string EntityType = "Message template";

    public async Task<MessageTemplateListResponse> ListAsync(CancellationToken cancellationToken) => new(
        [.. (await repository.ListTemplatesAsync(cancellationToken)).Select(ToResponse)],
        MessageTemplate.AllChannels,
        await access.MayAsync(Permissions.Administration.ManageSettings, cancellationToken));

    public async Task<Result<MessageTemplateResponse>> ChangeAsync(Guid id, MessageTemplateRequest request, CancellationToken cancellationToken)
    {
        if (await repository.FindTemplateAsync(id, cancellationToken) is not { } template)
        {
            return AdministrationErrors.TemplateNotFound;
        }

        // The check that keeps secret dates out of messages to clients. The subject is read on a locked phone, so it counts too.
        foreach (var (name, text) in new[] { ("subject", request.Subject!), ("body", request.Body!) })
        {
            if (template.FindUnknownField(text) is { } field)
            {
                var secret = field is "audit_date" or "window_start" or "window_end" && template.DateRule != DateRule.Internal;
                return AdministrationErrors.Field("templates.field_not_allowed", name, secret
                    ? $"Remove {{{{{field}}}}}. This message can reach clients whose date is secret."
                    : $"{{{{{field}}}}} is not a field of this message.");
            }
        }

        template.Change(request.Channels!, request.Subject!, request.Body!, request.Enabled, access.Now);
        return await SaveAsync(template, $"Template changed. Channels: {string.Join(", ", template.Channels)}. {(template.Enabled ? "On" : "Off")}.", cancellationToken);
    }

    public async Task<Result<MessageTemplateResponse>> SwitchAsync(Guid id, SwitchRequest request, CancellationToken cancellationToken)
    {
        if (await repository.FindTemplateAsync(id, cancellationToken) is not { } template)
        {
            return AdministrationErrors.TemplateNotFound;
        }

        template.Switch(request.Enabled, access.Now);
        return await SaveAsync(template, request.Enabled ? "Message turned on." : "Message turned off.", cancellationToken);
    }

    private async Task<Result<MessageTemplateResponse>> SaveAsync(MessageTemplate template, string detail, CancellationToken cancellationToken)
    {
        await repository.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, template.EventName, template.Id, detail), cancellationToken);
        return ToResponse(template);
    }

    private static MessageTemplateResponse ToResponse(MessageTemplate t) => new(
        t.Id, t.EventName, t.SentTo, t.DateRule.ToString(), t.Channels, t.Subject, t.Body, t.Enabled, t.Fields, t.UpdatedAt);
}

public sealed class MessageTemplateRequestValidator : AbstractValidator<MessageTemplateRequest>
{
    public MessageTemplateRequestValidator()
    {
        RuleFor(x => x.Channels).NotEmpty().WithMessage("Choose at least one channel.")
            .Must(channels => channels is null || channels.All(MessageTemplate.AllChannels.Contains)).WithMessage("Choose from the channels in the list.");
        RuleFor(x => x.Subject).NotEmpty().WithMessage("Enter the subject.").MaximumLength(MessageTemplate.SubjectMaxLength)
            .Must(subject => subject is null || !subject.Trim().Contains('\n', StringComparison.Ordinal)).WithMessage("Keep the subject on one line.");
        RuleFor(x => x.Body).NotEmpty().WithMessage("Enter the message.").MaximumLength(MessageTemplate.BodyMaxLength);
    }
}
