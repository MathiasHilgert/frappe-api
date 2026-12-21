using Microsoft.Extensions.Options;

namespace Frappe.Identity.Infrastructure.Passwords;

[OptionsValidator]
internal sealed partial class LeakedPasswordsOptionsValidator : IValidateOptions<LeakedPasswordsOptions>;
