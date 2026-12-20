using Microsoft.Extensions.Options;

namespace Frappe.Geo.Infrastructure.Addresses.Georef;

[OptionsValidator]
internal sealed partial class GeorefAddressesOptionsValidator : IValidateOptions<GeorefAddressesOptions>;
