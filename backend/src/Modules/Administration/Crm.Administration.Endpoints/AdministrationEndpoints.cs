using Crm.Administration.Application;
using Crm.Administration.Contracts;
using Crm.Identity.Contracts;
using Crm.Web.Common.Authorization;
using Crm.Web.Common.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Crm.Administration.Endpoints;

public static class AdministrationEndpoints
{
    /// <summary>Maps message templates, retention and the audit log under the given versioned API group.</summary>
    public static IEndpointRouteBuilder MapAdministrationEndpoints(this IEndpointRouteBuilder api)
    {
        var templates = api.MapGroup("/message-templates").WithTags("Message templates");
        templates.MapGet("/", async (TemplateService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)))
            .RequirePermission(Permissions.Administration.ReadSettings);

        templates.MapPut("/{id:guid}", async (Guid id, MessageTemplateRequest request, TemplateService service, CancellationToken ct) =>
                (await service.ChangeAsync(id, request, ct)).ToHttp())
            .Validate<MessageTemplateRequest>()
            .RequirePermission(Permissions.Administration.ManageSettings)
            .WithSummary("Change the wording and channels. Fields that could give a secret date away are refused.");

        templates.MapPut("/{id:guid}/enabled", async (Guid id, SwitchRequest request, TemplateService service, CancellationToken ct) =>
                (await service.SwitchAsync(id, request, ct)).ToHttp())
            .RequirePermission(Permissions.Administration.ManageSettings);

        var retention = api.MapGroup("/retention").WithTags("Retention").RequirePermission(Permissions.Administration.ManageDataRequests);
        retention.MapGet("/", async (RetentionService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)));

        retention.MapPut("/{id:guid}", async (Guid id, RetentionPolicyRequest request, RetentionService service, CancellationToken ct) =>
                (await service.ChangeAsync(id, request, ct)).ToHttp())
            .Validate<RetentionPolicyRequest>();

        var log = api.MapGroup("/audit-log").WithTags("Audit log").RequirePermission(Permissions.AuditLog.Read);
        log.MapGet("/", async (DateOnly? from, DateOnly? to, AuditLogService service, CancellationToken ct) => (await service.ListAsync(from, to, ct)).ToHttp())
            .WithSummary("Changes, file views and sign-ins in a period, newest first. The last 30 days when none is given.");

        log.MapGet("/check", async (AuditLogService service, CancellationToken ct) => Results.Ok(await service.CheckAsync(ct)))
            .WithSummary("Go through the whole log and check that no entry was changed or taken out.");
        return api;
    }
}
