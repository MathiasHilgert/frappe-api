using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Audit.Application.Seals.SealAudit.SealAudit;

namespace Frappe.Audit.Presentation.Seals.SealAudit;

[Schedule("0 5 * * * ?"), Global]
internal sealed class SealAuditJob(ICommandHandler<Command, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken) =>
        handler.Handle(new(), cancellationToken);
}
