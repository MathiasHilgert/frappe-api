using Microsoft.Extensions.Options;

namespace Frappe.Media.Infrastructure.Worker;

[OptionsValidator]
internal sealed partial class WorkerOptionsValidator : IValidateOptions<WorkerOptions>;
