using Frappe.Geo.Domain.Countries;

namespace Frappe.Geo.Application.Countries.GetCountry;

internal interface IGetCountryQueryService
{
    Task<CountryProfile?> GetAsync(CountryCode code, CancellationToken cancellationToken);
}
