using Crm.Clients.Application.Abstractions;
using Crm.Clients.Application.Companies;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Commercial;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Files;
using Crm.SharedKernel.Results;

namespace Crm.Clients.Application.Commercial;

/// <summary>
/// The name and logo the application goes by. They are shown on the sign-in page, so reading
/// them needs no account; only an Admin changes them.
/// </summary>
public sealed class BrandingService(
    ICommercialRepository commercial,
    IClientsUnitOfWork unitOfWork,
    ClientAccess access,
    IFileStore files,
    IAuditTrail audit)
{
    public const long MaxLogoBytes = 2 * 1024 * 1024;
    private const string FileField = "file";
    private static readonly string[] LogoExtensions = [".jpg", ".jpeg", ".png"];

    public async Task<BrandingResponse> GetAsync(CancellationToken cancellationToken)
    {
        var profile = await commercial.FindProfileAsync(cancellationToken) ?? BusinessProfile.Default();
        return new BrandingResponse(profile.AppName, profile.TradingName, profile.LogoFileId);
    }

    public async Task<Result<StoredFileContent>> OpenLogoAsync(CancellationToken cancellationToken)
    {
        var profile = await commercial.FindProfileAsync(cancellationToken);
        var content = profile?.LogoFileId is { } fileId ? await files.OpenAsync(fileId, cancellationToken) : null;
        return content is null ? ClientsErrors.FileMissing : content;
    }

    public async Task<Result<BusinessProfileResponse>> SetLogoAsync(KycUploadFile file, CancellationToken cancellationToken)
    {
        if (file.Size is 0 or > MaxLogoBytes)
        {
            return ClientsErrors.Field("files.size", FileField, "The logo must be 2 MB or smaller, and not empty.");
        }

        if (!LogoExtensions.Contains(Path.GetExtension(file.FileName).ToLowerInvariant()))
        {
            return ClientsErrors.Field("files.type", FileField, "Upload a JPG or PNG image.");
        }

        var profile = await commercial.FindProfileAsync(cancellationToken);
        if (profile is null)
        {
            profile = BusinessProfile.Default();
            commercial.Add(profile);
        }

        var replaced = profile.LogoFileId;
        var stored = await files.SaveAsync(file.Content, file.FileName, file.ContentType, cancellationToken);
        profile.SetLogo(stored.Id, stored.FileName, access.UserId, access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (replaced is { } old)
        {
            await files.DeleteAsync(old, cancellationToken);
        }

        await audit.WriteAsync(new AuditRecord("Update", "Business details", profile.TradingName, null, "Logo changed."), cancellationToken);
        return RateCardService.ToResponse(profile);
    }
}
