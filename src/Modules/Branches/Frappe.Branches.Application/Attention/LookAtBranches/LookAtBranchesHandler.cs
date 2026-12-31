using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Rosters;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Attention.LookAtBranches;

internal sealed class LookAtBranchesHandler(
    IRosterRepository rosters,
    BranchWatch watch,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<LookAtBranches, Result>
{
    public async ValueTask<Result> Handle(LookAtBranches command, CancellationToken cancellationToken)
    {
        // The hourly job looks at them too: what a branch needs is written once.
        if (!await rosters.HoldIfThereAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken))
            return Result.Success;

        return await watch.LookAsync(time.GetUtcNow(), cancellationToken);
    }
}
