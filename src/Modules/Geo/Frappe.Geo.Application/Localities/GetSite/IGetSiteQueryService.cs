using Frappe.Geo.Domain.Localities;

namespace Frappe.Geo.Application.Localities.GetSite;

internal interface IGetSiteQueryService
{
    Task<Site?> FindAsync(LocalityCode locality, CancellationToken cancellationToken);
}
