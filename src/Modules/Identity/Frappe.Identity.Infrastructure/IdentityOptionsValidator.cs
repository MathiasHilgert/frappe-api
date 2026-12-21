using Microsoft.Extensions.Options;

namespace Frappe.Identity.Infrastructure;

[OptionsValidator]
internal sealed partial class IdentityOptionsValidator : IValidateOptions<IdentityOptions>;
