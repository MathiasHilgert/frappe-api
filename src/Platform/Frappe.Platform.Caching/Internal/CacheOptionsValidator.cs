using Microsoft.Extensions.Options;

namespace Frappe.Platform.Caching.Internal;

[OptionsValidator]
internal sealed partial class CacheOptionsValidator : IValidateOptions<CacheOptions>;
