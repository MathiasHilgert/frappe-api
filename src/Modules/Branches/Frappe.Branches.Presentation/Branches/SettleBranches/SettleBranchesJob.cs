using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Command = Frappe.Branches.Application.Branches.SettleBranches.SettleBranches;

namespace Frappe.Branches.Presentation.Branches.SettleBranches;

[Schedule("0 10 * * * ?"), PerTenant]
internal sealed class SettleBranchesJob(ICommandHandler<Command, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken) =>
        handler.Handle(new(context.ScheduledAt), cancellationToken);
}
