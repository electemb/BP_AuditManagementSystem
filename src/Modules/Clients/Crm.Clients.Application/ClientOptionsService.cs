using Crm.Clients.Application.Abstractions;
using Crm.Clients.Contracts;
using Crm.Clients.Domain.Leads;
using Crm.Identity.Contracts;
using Crm.Identity.Contracts.Directory;
using Crm.Portals.Contracts;

namespace Crm.Clients.Application;

public sealed class ClientOptionsService(
    IUserLookup users, ISchemeDirectory schemes, ICompanyRepository companies, ClientAccess access)
{
    public async Task<ClientOptionsResponse> GetAsync(CancellationToken cancellationToken)
    {
        // Sales people own leads and accounts. Whoever is filling in the form may also take one.
        var owners = (await users.ListActiveInRoleAsync(RoleNames.Sales, cancellationToken)).ToList();
        if (owners.TrueForAll(o => o.Id != access.UserId)
            && (await users.GetNamesAsync([access.UserId], cancellationToken)).TryGetValue(access.UserId, out var me))
        {
            owners.Add(new UserSummary(access.UserId, me));
        }

        return new ClientOptionsResponse(
            [.. owners.OrderBy(o => o.FullName).Select(o => new OwnerOption(o.Id, o.FullName))],
            [.. (await schemes.ListAsync(cancellationToken)).Select(s => new SchemeOption(s.Code, s.Name, s.PortalName, s.FacilityIdLabel, s.IsLive))],
            [.. (await companies.ListAsync(cancellationToken)).Select(c => new CompanyOption(c.Id, c.TradeName, c.Relationship.ToString()))],
            ClientLists.LeadSources, ClientLists.LostReasons, ClientLists.Countries, ClientLists.IndianStates,
            ClientLists.EuCountries, ClientLists.ContactRoles, ClientLists.KycDocumentTypes, ClientLists.FacilityTypes,
            ClientLists.Processes, ClientLists.ConsentChannels, Lead.PrivacyNoticeVersion);
    }
}
