using Frappe.Geo.Application.Ports;

namespace Frappe.Geo.Infrastructure.Addresses.Georef;

/// <summary>Georef, the address normaliser of Argentina's government, as an address provider.</summary>
internal interface IGeorefAddresses : IAddressProvider;
