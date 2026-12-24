using Microsoft.Extensions.Options;

namespace Frappe.Audit.Infrastructure.Retention;

[OptionsValidator]
internal sealed partial class RetentionOptionsValidator : IValidateOptions<RetentionOptions>;
