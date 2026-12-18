using Frappe.Geo.Application.Ports;

namespace Frappe.Geo.Infrastructure.Addresses.Google;

/// <summary>Google as an address provider: Places autocomplete to suggest, Geocoding to resolve.</summary>
internal interface IGoogleAddresses : IAddressProvider;
