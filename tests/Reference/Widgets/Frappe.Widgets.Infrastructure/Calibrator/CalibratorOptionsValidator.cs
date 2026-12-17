using Microsoft.Extensions.Options;

namespace Frappe.Widgets.Infrastructure.Calibrator;

[OptionsValidator]
internal sealed partial class CalibratorOptionsValidator : IValidateOptions<CalibratorOptions>;
