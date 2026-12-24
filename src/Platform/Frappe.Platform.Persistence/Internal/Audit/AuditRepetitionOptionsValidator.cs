using Microsoft.Extensions.Options;

namespace Frappe.Platform.Persistence.Internal.Audit;

[OptionsValidator]
internal sealed partial class AuditRepetitionOptionsValidator : IValidateOptions<AuditRepetitionOptions>;
