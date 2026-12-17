using Frappe.Platform.Persistence.Migrations;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Persistence.Internal.Migrations;

[OptionsValidator]
internal sealed partial class MigratorOptionsValidator : IValidateOptions<MigratorOptions>;
