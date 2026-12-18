using Frappe.Geo.Domain.Countries;

namespace Frappe.Geo.Application.Ports;

/// <summary>The address providers of each country.</summary>
internal interface IAddressProviders
{
    /// <summary>The providers of a country, in the order they are tried; none when it has no address service.</summary>
    IReadOnlyList<IAddressProvider> For(CountryCode country);
}
