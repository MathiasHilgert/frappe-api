using Microsoft.Extensions.Options;

namespace Frappe.Widgets.Infrastructure.Acme;

[OptionsValidator]
internal sealed partial class AcmeOptionsValidator : IValidateOptions<AcmeOptions>;
