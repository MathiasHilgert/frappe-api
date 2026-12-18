using Microsoft.Extensions.Options;

namespace Frappe.Geo.Infrastructure.Addresses;

[OptionsValidator]
internal sealed partial class AddressOptionsValidator : IValidateOptions<AddressOptions>;
