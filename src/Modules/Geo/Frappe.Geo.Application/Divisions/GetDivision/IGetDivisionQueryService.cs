using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;

namespace Frappe.Geo.Application.Divisions.GetDivision;

internal interface IGetDivisionQueryService
{
    /// <summary>The division of that code, retired or not; of that country, when one is given.</summary>
    Task<DivisionDetails?> GetAsync(CountryCode? country, DivisionCode code, CancellationToken cancellationToken);
}
