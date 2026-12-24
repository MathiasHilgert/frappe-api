using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Audit.Application.Retention.KeepPeriods.KeepPeriods;

namespace Frappe.Audit.Presentation.Retention.KeepPeriods;

[Schedule("0 20 * * * ?"), Global]
internal sealed class KeepPeriodsJob(ICommandHandler<Command, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        return handler.Handle(new(context.ScheduledAt), cancellationToken);
    }
}
