using Crm.Clients.Application.Abstractions;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Commercial;
using Crm.Portals.Contracts;
using Crm.SharedKernel.Auditing;
using Crm.SharedKernel.Results;

namespace Crm.Clients.Application.Commercial;

/// <summary>
/// The organisation's business details and the rate cards that price a new quotation
/// (SRS FR-QT-02). Both are kept by an Admin.
/// </summary>
public sealed class RateCardService(
    ICommercialRepository commercial,
    IClientsUnitOfWork unitOfWork,
    ClientAccess access,
    ISchemeDirectory schemes,
    IAuditTrail audit)
{
    private const string EntityType = "Rate card";

    /// <summary>The saved business details, or the starting values while nothing has been saved.</summary>
    public async Task<BusinessProfile> CurrentProfileAsync(CancellationToken cancellationToken) =>
        await commercial.FindProfileAsync(cancellationToken) ?? BusinessProfile.Default();

    public async Task<BusinessProfileResponse> GetProfileAsync(CancellationToken cancellationToken) =>
        ToResponse(await CurrentProfileAsync(cancellationToken));

    public async Task<Result<BusinessProfileResponse>> UpdateProfileAsync(BusinessProfileRequest request, CancellationToken cancellationToken)
    {
        var profile = await commercial.FindProfileAsync(cancellationToken);
        if (profile is null)
        {
            profile = BusinessProfile.Default();
            commercial.Add(profile);
        }

        profile.Update(
            new BusinessDetails(
                request.TradingName, request.LegalName, request.Gstin, request.Pan, request.State, request.Phone, request.Email,
                request.Address, request.AdvancePercent, request.DiscountLimitPercent, request.GstRatePercent, request.SacCode,
                request.LutNumber),
            access.UserId, access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditRecord("Update", "Business details", profile.TradingName, null, "Business details and commercial rules changed."),
            cancellationToken);
        return ToResponse(profile);
    }

    public async Task<IReadOnlyList<RateCardResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var names = await SchemeNamesAsync(cancellationToken);
        return [.. (await commercial.ListRateCardsAsync(cancellationToken)).Select(card => ToResponse(card, names))];
    }

    public async Task<Result<RateCardResponse>> CreateAsync(RateCardRequest request, CancellationToken cancellationToken)
    {
        var names = await SchemeNamesAsync(cancellationToken);
        if (Check(request, names) is { } invalid)
        {
            return invalid;
        }

        var card = RateCard.Create(ToDetails(request, names), access.Now);
        commercial.Add(card);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync("Create", card, names, "Rate card added.", cancellationToken);
        return ToResponse(card, names);
    }

    public async Task<Result<RateCardResponse>> UpdateAsync(Guid id, RateCardRequest request, CancellationToken cancellationToken)
    {
        var card = await commercial.FindRateCardAsync(id, cancellationToken);
        if (card is null)
        {
            return ClientsErrors.RateCardNotFound;
        }

        var names = await SchemeNamesAsync(cancellationToken);
        if (Check(request, names) is { } invalid)
        {
            return invalid;
        }

        card.Update(ToDetails(request, names), access.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync("Update", card, names, "Rate card changed.", cancellationToken);
        return ToResponse(card, names);
    }

    /// <summary>A second rate card with the same prices, ready to be given new dates.</summary>
    public async Task<Result<RateCardResponse>> CopyAsync(Guid id, CancellationToken cancellationToken)
    {
        var source = await commercial.FindRateCardAsync(id, cancellationToken);
        if (source is null)
        {
            return ClientsErrors.RateCardNotFound;
        }

        var names = await SchemeNamesAsync(cancellationToken);
        var copy = RateCard.Create(source.ToDetails(), access.Now);
        commercial.Add(copy);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync("Create", copy, names, "Rate card copied.", cancellationToken);
        return ToResponse(copy, names);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var card = await commercial.FindRateCardAsync(id, cancellationToken);
        if (card is null)
        {
            return ClientsErrors.RateCardNotFound;
        }

        var names = await SchemeNamesAsync(cancellationToken);
        commercial.Remove(card);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await WriteAsync("Delete", card, names, "Rate card deleted.", cancellationToken);
        return Result.Success();
    }

    private static BusinessProfileResponse ToResponse(BusinessProfile profile) => new(
        profile.TradingName, profile.LegalName, profile.Gstin, profile.Pan, profile.State, profile.Phone, profile.Email,
        profile.Address, profile.AdvancePercent, profile.DiscountLimitPercent, profile.GstRatePercent, profile.SacCode,
        profile.LutNumber, profile.UpdatedAt, ClientLists.IndianStates);

    private static RateCardResponse ToResponse(RateCard card, IReadOnlyDictionary<string, string> schemeNames) => new(
        card.Id, card.SchemeCode, schemeNames.GetValueOrDefault(card.SchemeCode, card.SchemeCode), card.Region.ToString(),
        card.Currency, card.DayRate, card.ReportFee, card.LodgingPerNight, card.PortalFee, card.ValidFrom, card.ValidTo,
        [.. card.Bands.OrderBy(b => b.WorkersUpTo).Select(b => new SizeBandRequest(b.WorkersUpTo, b.ManDays))]);

    private static Error? Check(RateCardRequest request, IReadOnlyDictionary<string, string> schemeNames) =>
        schemeNames.ContainsKey(request.SchemeCode.Trim())
            ? null
            : ClientsErrors.Field("rate_cards.scheme_unknown", nameof(request.SchemeCode), "Choose a scheme.");

    private static RateCardDetails ToDetails(RateCardRequest request, IReadOnlyDictionary<string, string> schemeNames) => new(
        schemeNames.Keys.First(code => string.Equals(code, request.SchemeCode.Trim(), StringComparison.OrdinalIgnoreCase)),
        Enum.Parse<RateRegion>(request.Region), request.DayRate, request.ReportFee, request.LodgingPerNight,
        request.PortalFee ?? 0m, request.ValidFrom!.Value, request.ValidTo!.Value,
        [.. request.Bands.Select(b => new SizeBand(b.WorkersUpTo, b.ManDays))]);

    private Task WriteAsync(
        string action, RateCard card, IReadOnlyDictionary<string, string> schemeNames, string detail, CancellationToken cancellationToken) =>
        audit.WriteAsync(
            new AuditRecord(action, EntityType, $"{schemeNames.GetValueOrDefault(card.SchemeCode, card.SchemeCode)}, {card.Region}", card.Id, detail),
            cancellationToken);

    private async Task<IReadOnlyDictionary<string, string>> SchemeNamesAsync(CancellationToken cancellationToken) =>
        (await schemes.ListAsync(cancellationToken)).ToDictionary(s => s.Code, s => s.Name, StringComparer.OrdinalIgnoreCase);
}
