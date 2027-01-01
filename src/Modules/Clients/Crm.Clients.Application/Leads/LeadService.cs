using Crm.Clients.Application.Abstractions;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Leads;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Directory;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;
using Crm.SharedKernel.Security;

namespace Crm.Clients.Application.Leads;

/// <summary>Leads from first contact to the point they are converted or lost (SRS FR-LEAD).</summary>
public sealed class LeadService(
    ILeadRepository leads, IClientsUnitOfWork unitOfWork, ClientAccess access, IUserLookup users, IAuditTrail audit)
{
    private const string EntityType = "Lead";

    public async Task<IReadOnlyList<LeadResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var items = await leads.ListAsync(await OwnerFilterAsync(cancellationToken), cancellationToken);
        var names = await users.GetNamesAsync([.. items.Where(l => l.OwnerId.HasValue).Select(l => l.OwnerId!.Value).Distinct()], cancellationToken);
        var unmask = await access.ScopeAsync(Permissions.Enrollment.ViewUnmasked, cancellationToken);
        var me = access.UserId;
        return
        [
            .. items.Select(lead => ToResponse(
                lead, names, unmask == PermissionScope.All || (unmask == PermissionScope.Own && lead.OwnerId == me))),
        ];
    }

    public async Task<Result<LeadResponse>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var lead = await FindVisibleAsync(id, cancellationToken);
        return lead is null ? ClientsErrors.LeadNotFound : await ToDetailAsync(lead, cancellationToken);
    }

    public async Task<Result<LeadResponse>> CreateAsync(LeadRequest request, CancellationToken cancellationToken)
    {
        if (!request.Consent)
        {
            return ClientsErrors.Field("leads.consent_required", nameof(request.Consent), "Consent is needed before personal details are saved.");
        }

        if (Prepare(request, current: null) is not { } input)
        {
            return MaskedValueSent();
        }

        if (input.Stage == LeadStage.Converted)
        {
            return ClientsErrors.ConvertNeedsEnrollment;
        }

        // A new lead cannot start with a promise that is already broken.
        if (request.NextFollowUpOn is { } next && next < access.Today)
        {
            return ClientsErrors.Field("leads.follow_up_in_past", nameof(request.NextFollowUpOn), "Choose today or a later date.");
        }

        var lead = Lead.Create(input.Details, input.Stage, request.LostReason, request.NextFollowUpOn, access.UserId, access.Now);
        leads.Add(lead);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Create", EntityType, lead.BusinessName, lead.Id), cancellationToken);
        return await ToDetailAsync(lead, cancellationToken);
    }

    public async Task<Result<LeadResponse>> UpdateAsync(Guid id, LeadRequest request, CancellationToken cancellationToken)
    {
        var lead = await FindVisibleAsync(id, cancellationToken);
        if (lead is null)
        {
            return ClientsErrors.LeadNotFound;
        }

        if (Prepare(request, lead) is not { } input)
        {
            return MaskedValueSent();
        }

        if (input.Stage == LeadStage.Converted && lead.Stage != LeadStage.Converted)
        {
            return ClientsErrors.ConvertNeedsEnrollment;
        }

        lead.Update(input.Details, input.Stage, request.LostReason, request.NextFollowUpOn, access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(new AuditRecord("Update", EntityType, lead.BusinessName, lead.Id), cancellationToken);
        return await ToDetailAsync(lead, cancellationToken);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var lead = await FindVisibleAsync(id, cancellationToken);
        if (lead is null)
        {
            return ClientsErrors.LeadNotFound;
        }

        leads.Remove(lead);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Delete", EntityType, lead.BusinessName, lead.Id, $"{lead.Activities.Count} activities removed with it."),
            cancellationToken);
        return Result.Success();
    }

    public async Task<Result<LeadResponse>> LogActivityAsync(Guid id, LogActivityRequest request, CancellationToken cancellationToken)
    {
        var lead = await FindVisibleAsync(id, cancellationToken);
        if (lead is null)
        {
            return ClientsErrors.LeadNotFound;
        }

        if (request.OccurredOn > access.Today)
        {
            return ClientsErrors.Field("leads.activity_in_future", nameof(request.OccurredOn), "The date cannot be in the future.");
        }

        if (request.NextFollowUpOn is { } next && next < access.Today)
        {
            return ClientsErrors.Field("leads.follow_up_in_past", nameof(request.NextFollowUpOn), "Choose today or a later date.");
        }

        var open = lead.Stage is not (LeadStage.Converted or LeadStage.Lost);
        if (!open && (request.NextFollowUpOn.HasValue || !string.IsNullOrEmpty(request.Stage)))
        {
            return ClientsErrors.LeadClosed;
        }

        lead.LogActivity(Enum.Parse<LeadActivityType>(request.Type), request.OccurredOn, request.Summary, access.UserId, access.Now);
        if (!string.IsNullOrEmpty(request.Stage))
        {
            lead.MoveTo(Enum.Parse<LeadStage>(request.Stage), null, access.Now);
        }

        if (request.NextFollowUpOn is { } followUp)
        {
            lead.SetFollowUp(followUp, access.Now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ToDetailAsync(lead, cancellationToken);
    }

    public async Task<Result<LeadResponse>> MoveAsync(Guid id, MoveLeadRequest request, CancellationToken cancellationToken)
    {
        var lead = await FindVisibleAsync(id, cancellationToken);
        if (lead is null)
        {
            return ClientsErrors.LeadNotFound;
        }

        var stage = Enum.Parse<LeadStage>(request.Stage);
        if (stage == LeadStage.Converted)
        {
            return ClientsErrors.ConvertNeedsEnrollment;
        }

        if (stage != lead.Stage)
        {
            var from = lead.Stage;
            lead.MoveTo(stage, stage == LeadStage.Lost ? request.LostReason ?? "No reply" : null, access.Now);
            if (stage != LeadStage.Lost && lead.NextFollowUpOn is null)
            {
                // A reopened lead needs a promise again; two days matches a new lead's default.
                lead.SetFollowUp(access.Today.AddDays(2), access.Now);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(
                new AuditRecord("Update", EntityType, lead.BusinessName, lead.Id, $"Stage {from} to {stage}."), cancellationToken);
        }

        return await ToDetailAsync(lead, cancellationToken);
    }

    public async Task<Result<LeadResponse>> SetFollowUpAsync(Guid id, SetFollowUpRequest request, CancellationToken cancellationToken)
    {
        var lead = await FindVisibleAsync(id, cancellationToken);
        if (lead is null)
        {
            return ClientsErrors.LeadNotFound;
        }

        if (lead.Stage is LeadStage.Converted or LeadStage.Lost)
        {
            return ClientsErrors.LeadClosed;
        }

        lead.SetFollowUp(request.NextFollowUpOn, access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await ToDetailAsync(lead, cancellationToken);
    }

    public async Task<Result> AssignAsync(AssignLeadsRequest request, CancellationToken cancellationToken)
    {
        var ownerFilter = await OwnerFilterAsync(cancellationToken);
        var names = await users.GetNamesAsync([request.OwnerId], cancellationToken);
        if (!names.TryGetValue(request.OwnerId, out var ownerName))
        {
            return ClientsErrors.Field("leads.owner_unknown", nameof(request.OwnerId), "Choose an owner.");
        }

        var selected = await leads.FindManyAsync(request.LeadIds, cancellationToken);
        var visible = selected.Where(l => ownerFilter is null || l.OwnerId == ownerFilter).ToList();
        foreach (var lead in visible)
        {
            lead.AssignTo(request.OwnerId, access.Now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        foreach (var lead in visible)
        {
            await audit.WriteAsync(
                new AuditRecord("Update", EntityType, lead.BusinessName, lead.Id, $"Owner set to {ownerName}."), cancellationToken);
        }

        return Result.Success();
    }

    /// <summary>The phone or email in full. Needs a reason, which is written to the audit log.</summary>
    public async Task<Result<RevealResponse>> RevealAsync(Guid id, RevealRequest request, CancellationToken cancellationToken)
    {
        var lead = await FindVisibleAsync(id, cancellationToken);
        if (lead is null)
        {
            return ClientsErrors.LeadNotFound;
        }

        if (!await access.CanUnmaskAsync(lead.OwnerId, cancellationToken))
        {
            return ClientsErrors.UnmaskNotAllowed;
        }

        await audit.WriteAsync(
            new AuditRecord("Reveal", EntityType, lead.BusinessName, lead.Id, $"Showed the {request.Field} in full.", request.Reason.Trim()),
            cancellationToken);
        return new RevealResponse((request.Field == "phone" ? lead.Phone : lead.Email) ?? string.Empty);
    }

    private static Result<LeadResponse> MaskedValueSent() => ClientsErrors.Field(
        "clients.masked_value", nameof(LeadRequest.Phone), "Enter the full number, or leave the masked value unchanged.");

    private static (LeadDetails Details, LeadStage Stage)? Prepare(LeadRequest request, Lead? current)
    {
        var phone = MaskedInput.Resolve(request.Phone, current?.Phone, PersonalData.MaskPhone);
        var email = MaskedInput.Resolve(request.Email, current?.Email, PersonalData.MaskEmail);
        if (string.IsNullOrEmpty(phone) || email is null)
        {
            return null;
        }

        var details = new LeadDetails(
            request.BusinessName, request.SchemeCode?.ToUpperInvariant(), request.Source, request.Country, request.City,
            request.Workers, request.EstimatedValue, request.ContactName, request.JobTitle, phone, email, request.OwnerId,
            request.Notes);
        return (details, Enum.Parse<LeadStage>(request.Stage));
    }

    private async Task<Guid?> OwnerFilterAsync(CancellationToken cancellationToken) =>
        await access.ScopeAsync(Permissions.Leads.Read, cancellationToken) == PermissionScope.All ? null : access.UserId;

    private async Task<Lead?> FindVisibleAsync(Guid id, CancellationToken cancellationToken)
    {
        var lead = await leads.FindAsync(id, cancellationToken);
        var ownerFilter = await OwnerFilterAsync(cancellationToken);
        return lead is not null && (ownerFilter is null || lead.OwnerId == ownerFilter) ? lead : null;
    }

    private async Task<LeadResponse> ToDetailAsync(Lead lead, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. lead.Activities.Select(a => a.RecordedBy).Append(lead.OwnerId ?? Guid.Empty).Where(g => g != Guid.Empty).Distinct()];
        var names = await users.GetNamesAsync(ids, cancellationToken);
        var activities = lead.Activities
            .OrderByDescending(a => a.OccurredOn).ThenByDescending(a => a.CreatedAt)
            .Select(a => new LeadActivityResponse(a.Id, a.Type.ToString(), a.OccurredOn, a.Summary, names.GetValueOrDefault(a.RecordedBy)))
            .ToList();
        return ToResponse(lead, names, await access.CanUnmaskAsync(lead.OwnerId, cancellationToken)) with { Activities = activities };
    }

    private static LeadResponse ToResponse(Lead lead, IReadOnlyDictionary<Guid, string> names, bool canUnmask) => new(
        lead.Id, lead.BusinessName, lead.SchemeCode, lead.Source, lead.Country, lead.City, lead.Workers, lead.EstimatedValue,
        lead.ContactName, lead.JobTitle, PersonalData.MaskPhone(lead.Phone), PersonalData.MaskEmail(lead.Email),
        canUnmask,
        lead.OwnerId, lead.OwnerId is { } owner ? names.GetValueOrDefault(owner) : null, lead.Stage.ToString(), lead.LostReason,
        lead.NextFollowUpOn, lead.Notes, lead.ConsentAt, lead.ConsentNoticeVersion, lead.CreatedAt);
}
