using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Identity.Application.Housekeeping.DeleteOldRequests.DeleteOldRequests;

namespace Frappe.Identity.Presentation.Housekeeping.DeleteOldRequests;

[Schedule("0 30 7 * * ?"), Global]
internal sealed class DeleteOldRequestsJob(ICommandHandler<Command, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        return handler.Handle(new(context.ScheduledAt), cancellationToken);
    }
}
