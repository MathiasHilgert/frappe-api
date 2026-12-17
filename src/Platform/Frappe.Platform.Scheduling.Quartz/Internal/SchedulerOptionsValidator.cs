using Microsoft.Extensions.Options;

namespace Frappe.Platform.Scheduling.Quartz.Internal;

[OptionsValidator]
internal sealed partial class SchedulerOptionsValidator : IValidateOptions<SchedulerOptions>;
