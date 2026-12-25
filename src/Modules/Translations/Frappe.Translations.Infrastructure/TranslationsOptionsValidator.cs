using Microsoft.Extensions.Options;

namespace Frappe.Translations.Infrastructure;

[OptionsValidator]
internal sealed partial class TranslationsOptionsValidator : IValidateOptions<TranslationsOptions>;
