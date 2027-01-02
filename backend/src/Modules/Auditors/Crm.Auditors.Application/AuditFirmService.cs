using Crm.Auditors.Application.Abstractions;
using Crm.Auditors.Contracts;
using Crm.Auditors.Domain;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;
using FluentValidation;

namespace Crm.Auditors.Application;

/// <summary>The firms that supply external auditors (SRS FR-ADR-01).</summary>
public sealed class AuditFirmService(
    IAuditFirmRepository firms,
    IAuditorRepository auditors,
    IAuditorsUnitOfWork unitOfWork,
    AuditorAccess access,
    IValidator<AuditFirmRequest> validator,
    IFileStore files,
    IAuditTrail audit)
{
    private const string EntityType = "Audit firm";

    public async Task<Result<AuditFirmListResponse>> ListAsync(CancellationToken cancellationToken)
    {
        if (!await access.MayReadAsync(cancellationToken))
        {
            return new AuditFirmListResponse([], false, false, access.Today);
        }

        var people = (await auditors.ListAsync(cancellationToken)).Where(a => a.FirmId is not null).ToLookup(a => a.FirmId!.Value);
        return new AuditFirmListResponse(
            [.. (await firms.ListAsync(cancellationToken)).Select(f => ToResponse(f, people[f.Id]))],
            await access.MayCreateAsync(cancellationToken),
            await access.MayUpdateAsync(cancellationToken),
            access.Today);
    }

    public async Task<Result<AuditFirmResponse>> SaveAsync(Guid? id, AuditFirmRequest request, UploadFile? contract, CancellationToken cancellationToken)
    {
        if (!(id is null ? await access.MayCreateAsync(cancellationToken) : await access.MayUpdateAsync(cancellationToken)))
        {
            return AuditorsErrors.NotAllowed;
        }

        var firm = id is null ? null : await firms.FindAsync(id.Value, cancellationToken);
        if (id is not null && firm is null)
        {
            return AuditorsErrors.FirmNotFound;
        }

        var checkedRequest = await validator.ValidateAsync(request, cancellationToken);
        if (!checkedRequest.IsValid)
        {
            return AuditorsErrors.Invalid(checkedRequest.ByField());
        }

        if (contract is not null && UploadRules.Check(contract, "file") is { } badFile)
        {
            return badFile;
        }

        if (await firms.NameTakenAsync(request.Name!.Trim(), id, cancellationToken))
        {
            return AuditorsErrors.Field("audit_firms.name_taken", "name", "Another audit firm already has this name.");
        }

        var details = new AuditFirmDetails(
            request.Name, request.City!, request.TaxId!, request.ContactName!, request.Phone!, request.Email!,
            Enum.Parse<FirmStatus>(request.Status!), request.ContractFrom!.Value, request.ContractTo!.Value);
        var replaced = contract is null ? null : firm?.ContractFileId;
        var stored = contract is null ? null : await files.StoreAsync(contract, cancellationToken);
        if (firm is null)
        {
            firm = AuditFirm.Create(details, stored, access.Now)!;
            firms.Add(firm);
        }
        else
        {
            firm.Update(details, stored);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (replaced is { } old)
        {
            await files.DeleteAsync(old, cancellationToken);
        }

        await audit.WriteAsync(new AuditRecord(id is null ? "Create" : "Update", EntityType, firm.Name, firm.Id), cancellationToken);
        var people = (await auditors.ListAsync(cancellationToken)).Where(a => a.FirmId == firm.Id);
        return ToResponse(firm, people);
    }

    /// <summary>The signed contract, for those who keep the pool.</summary>
    public async Task<Result<StoredFileContent>> OpenContractAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await access.MaySeeTermsAsync(cancellationToken))
        {
            return AuditorsErrors.NotAllowed;
        }

        var firm = await firms.FindAsync(id, cancellationToken);
        if (firm is null)
        {
            return AuditorsErrors.FirmNotFound;
        }

        var content = firm.ContractFileId is { } fileId ? await files.OpenAsync(fileId, cancellationToken) : null;
        if (content is null)
        {
            return AuditorsErrors.FileMissing;
        }

        await audit.WriteAsync(new AuditRecord("File view", EntityType, firm.Name, firm.Id, $"Opened {firm.ContractFileName}."), cancellationToken);
        return content;
    }

    private static AuditFirmResponse ToResponse(AuditFirm firm, IEnumerable<Auditor> people) => new(
        firm.Id, firm.Name, firm.City, firm.TaxId, firm.ContactName, firm.Phone, firm.Email, firm.Status.ToString(),
        firm.ContractFrom, firm.ContractTo, firm.ContractFileName,
        [.. people.OrderBy(a => a.FullName).Select(a => new FirmAuditor(a.Id, a.FullName, a.BaseCity, a.Status.ToString()))]);
}
