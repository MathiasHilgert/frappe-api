using Frappe.Audit.Application.Seals.VerifyAudit;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Audit.Application.Seals.VerifyAudit.VerifyAudit;

namespace Frappe.Audit.Presentation.Seals.VerifyAudit;

/// <summary>What it finds is told by an event and an alert, and is no failure of the job.</summary>
[Schedule("0 40 4 * * ?"), Global]
internal sealed class VerifyAuditJob(ICommandHandler<Command, Result<AuditVerdict>> handler) : IJob
{
    public async ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        var verdict = await handler.Handle(new(From: null, To: null), cancellationToken);
        return verdict.IsFailure ? verdict.Error : Result.Success;
    }
}
