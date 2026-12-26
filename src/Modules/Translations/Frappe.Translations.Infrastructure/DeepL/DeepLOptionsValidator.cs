using Microsoft.Extensions.Options;

namespace Frappe.Translations.Infrastructure.DeepL;

[OptionsValidator]
internal sealed partial class DeepLOptionsValidator : IValidateOptions<DeepLOptions>;
