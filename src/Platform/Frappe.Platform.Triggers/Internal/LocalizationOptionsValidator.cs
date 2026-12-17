using Microsoft.Extensions.Options;

namespace Frappe.Platform.Triggers.Internal;

[OptionsValidator]
internal sealed partial class LocalizationOptionsValidator : IValidateOptions<LocalizationOptions>;
