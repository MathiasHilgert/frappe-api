using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Businesses.Application.Housekeeping.FindBusinessesToSettle.FindBusinessesToSettle;

namespace Frappe.Businesses.Presentation.Housekeeping.FindBusinessesToSettle;

/// <summary>Every ten minutes, which is the longest anybody waits for what this ends to be seen.</summary>
[Schedule("0 3/10 * * * ?"), Global]
internal sealed class FindBusinessesToSettleJob(ICommandHandler<Command, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        return handler.Handle(new(context.ScheduledAt), cancellationToken);
    }
}
