using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Translations.Application.Requests.WakeRequests.WakeRequests;

namespace Frappe.Translations.Presentation.Requests.WakeRequests;

[Schedule("0 40 * * * ?"), PerTenant]
internal sealed class WakeRequestsJob(ICommandHandler<Command, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken) =>
        handler.Handle(new(context.ScheduledAt), cancellationToken);
}
