using Frappe.Geo.Domain.Countries;

namespace Frappe.Geo.Application.Ports;

/// <summary>The file a government publishes with the holidays of one year. Reading it changes nothing anywhere.</summary>
internal interface IOfficialHolidays
{
    Task<OfficialFetch> GetAsync(CountryCode country, int year, CancellationToken cancellationToken);
}
