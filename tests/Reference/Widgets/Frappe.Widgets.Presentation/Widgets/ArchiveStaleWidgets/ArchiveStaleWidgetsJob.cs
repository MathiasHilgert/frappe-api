using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Widgets.Application.Widgets.ArchiveStaleWidgets.ArchiveStaleWidgets;

namespace Frappe.Widgets.Presentation.Widgets.ArchiveStaleWidgets;

[Schedule("0 0 3 * * ?"), PerTenant]
internal sealed class ArchiveStaleWidgetsJob(ICommandHandler<Command, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken) =>
        handler.Handle(new(context.ScheduledAt), cancellationToken);
}
