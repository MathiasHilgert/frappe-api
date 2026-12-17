using Microsoft.Extensions.Options;

namespace Frappe.Hosting.Defaults.Internal;

[OptionsValidator]
internal sealed partial class ApiOptionsValidator : IValidateOptions<ApiOptions>;
