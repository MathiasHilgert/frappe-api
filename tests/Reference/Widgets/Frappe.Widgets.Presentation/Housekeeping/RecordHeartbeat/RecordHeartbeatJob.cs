using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Widgets.Application.Housekeeping.RecordHeartbeat.RecordHeartbeat;

namespace Frappe.Widgets.Presentation.Housekeeping.RecordHeartbeat;

[Schedule("0 * * * * ?"), Global]
internal sealed class RecordHeartbeatJob(ICommandHandler<Command, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken) =>
        handler.Handle(new(context.ScheduledAt), cancellationToken);
}
