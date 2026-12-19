using Microsoft.Extensions.Options;

namespace Frappe.Geo.Infrastructure.Addresses.Google;

[OptionsValidator]
internal sealed partial class GoogleAddressesOptionsValidator : IValidateOptions<GoogleAddressesOptions>;
