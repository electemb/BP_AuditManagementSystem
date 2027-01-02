using Crm.Identity.Contracts;
using Crm.Portals.Contracts;
using Crm.Portals.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;
using Crm.SharedKernel.Security;

namespace Crm.Portals.Application;

public interface ISchemeRepository
{
    void Add(Scheme scheme);

    Task<Scheme?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Every scheme in its order. Read-only.</summary>
    Task<IReadOnlyList<Scheme>> ListAsync(CancellationToken cancellationToken);

    /// <returns>False when someone else has just added a scheme with the same code.</returns>
    Task<bool> TrySaveAsync(CancellationToken cancellationToken);
}

/// <summary>Sets up the audit schemes, so that adding one needs no change of the program (SRS FR-PRT-01, FR-CAP-03).</summary>
public sealed class SchemeService(ISchemeRepository schemes, ISchemeUsage usage, ICurrentUser currentUser, IPermissionService permissions, IAuditTrail audit)
{
    private const string EntityType = "Scheme";

    public async Task<SchemeListResponse> ListAsync(CancellationToken cancellationToken)
    {
        var audits = await usage.CountAuditsAsync(cancellationToken);
        return new SchemeListResponse(
            [.. (await schemes.ListAsync(cancellationToken)).Select(s => ToDetail(s, audits.GetValueOrDefault(s.Code)))],
            await permissions.GetScopeAsync(currentUser.Roles, Permissions.Schemes.Manage, cancellationToken) == PermissionScope.All);
    }

    public async Task<Result<SchemeDetail>> AddAsync(SchemeRequest request, CancellationToken cancellationToken)
    {
        var known = await schemes.ListAsync(cancellationToken);
        if (HasName(known, request, null))
        {
            return NameTaken();
        }

        var scheme = Scheme.Create(
            Scheme.CodeFor(request.Name!, [.. known.Select(s => s.Code)]), ToProfile(request), ToTracking(request), ToStatus(request), known.Count == 0 ? 1 : known.Max(s => s.SortOrder) + 1);
        schemes.Add(scheme);
        return await SaveAsync(scheme, "Create", $"Scheme added as {scheme.Status.ToString().ToLowerInvariant()}.", 0, cancellationToken);
    }

    /// <summary>
    /// Changes a scheme. Audits that are already on the portal keep the stages they started with; the other rules apply to them at once.
    /// </summary>
    public async Task<Result<SchemeDetail>> ChangeAsync(Guid id, SchemeRequest request, CancellationToken cancellationToken)
    {
        if (await schemes.FindAsync(id, cancellationToken) is not { } scheme)
        {
            return Error.NotFound("schemes.not_found", "This scheme no longer exists.");
        }

        if (HasName(await schemes.ListAsync(cancellationToken), request, id))
        {
            return NameTaken();
        }

        scheme.Change(ToProfile(request), ToTracking(request), ToStatus(request));
        return await SaveAsync(
            scheme, "Update",
            $"Scheme saved as {scheme.Status.ToString().ToLowerInvariant()}: review {(scheme.ReviewRequired ? "required" : "not required")}, late after {scheme.LateAfterDays} days, "
            + $"report copy {(scheme.StoresReport ? "allowed" : "not allowed")}, severities {string.Join(", ", scheme.Severities.Select(s => $"{s.Name} {s.Days} days"))}, stages {string.Join(", ", scheme.Stages)}.",
            (await usage.CountAuditsAsync(cancellationToken)).GetValueOrDefault(scheme.Code), cancellationToken);
    }

    private static bool HasName(IReadOnlyList<Scheme> known, SchemeRequest request, Guid? except) =>
        known.Any(s => s.Id != except && string.Equals(s.Name, request.Name!.Trim(), StringComparison.OrdinalIgnoreCase));

    private static Error NameTaken() => Error.Validation(
        "schemes.name_taken", "Another scheme has this name.", new Dictionary<string, string[]> { [nameof(SchemeRequest.Name)] = ["Another scheme has this name."] });

    private static SchemeProfile ToProfile(SchemeRequest request) =>
        new(request.Name!, request.PortalName!, request.PortalUrl!, request.FacilityIdLabel!, request.Qualification!);

    private static SchemeStatus ToStatus(SchemeRequest request) => Enum.Parse<SchemeStatus>(request.Status!);

    private static SchemeTracking ToTracking(SchemeRequest request) => new(
        request.ReviewRequired, [.. request.Stages!.Select(s => s!.Trim())], request.LateAfterDays!.Value, request.StoresReport,
        [.. request.Severities!.Select(s => new SchemeSeverity(s.Name!.Trim(), s.Days!.Value))]);

    private async Task<Result<SchemeDetail>> SaveAsync(Scheme scheme, string action, string detail, int audits, CancellationToken cancellationToken)
    {
        if (!await schemes.TrySaveAsync(cancellationToken))
        {
            return NameTaken();
        }

        await audit.WriteAsync(new AuditRecord(action, EntityType, scheme.Name, scheme.Id, detail), cancellationToken);
        return ToDetail(scheme, audits);
    }

    private static SchemeDetail ToDetail(Scheme s, int audits) => new(
        s.Id, s.Code, s.Name, s.PortalName, s.PortalUrl, s.FacilityIdLabel, s.Qualification, s.Status.ToString(), s.ReviewRequired, s.StoresReport, s.LateAfterDays,
        [.. s.Severities.Select(x => new SchemeSeveritySummary(x.Name, x.Days))], s.Stages, audits);
}
