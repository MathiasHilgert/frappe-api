using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Audit.Application.Erasures.EraseTenants.EraseTenants;

namespace Frappe.Audit.Presentation.Erasures.EraseTenants;

[Schedule("0 9/10 * * * ?"), Global]
internal sealed class EraseTenantsJob(ICommandHandler<Command, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken) =>
        handler.Handle(new(), cancellationToken);
}
