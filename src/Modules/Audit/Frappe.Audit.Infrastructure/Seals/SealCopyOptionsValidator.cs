using Microsoft.Extensions.Options;

namespace Frappe.Audit.Infrastructure.Seals;

[OptionsValidator]
internal sealed partial class SealCopyOptionsValidator : IValidateOptions<SealCopyOptions>;
