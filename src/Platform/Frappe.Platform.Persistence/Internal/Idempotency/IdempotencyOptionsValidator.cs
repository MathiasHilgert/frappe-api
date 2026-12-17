using Microsoft.Extensions.Options;

namespace Frappe.Platform.Persistence.Internal.Idempotency;

[OptionsValidator]
internal sealed partial class IdempotencyOptionsValidator : IValidateOptions<IdempotencyOptions>;
