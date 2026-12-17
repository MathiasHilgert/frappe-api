using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Localities;

namespace Frappe.Geo.Application.Localities.GetLocality;

internal interface IGetLocalityQueryService
{
    /// <summary>The locality of that code, retired or not; of that country, when one is given.</summary>
    Task<LocalityDetails?> GetAsync(CountryCode? country, LocalityCode code, CancellationToken cancellationToken);
}
