using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Businesses.Application.Housekeeping.DeleteOldCreationRequests.DeleteOldCreationRequests;

namespace Frappe.Businesses.Presentation.Housekeeping.DeleteOldCreationRequests;

/// <summary>Every hour, because each run deletes a batch.</summary>
[Schedule("0 55 * * * ?"), Global]
internal sealed class DeleteOldCreationRequestsJob(ICommandHandler<Command, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        return handler.Handle(new(context.ScheduledAt), cancellationToken);
    }
}
