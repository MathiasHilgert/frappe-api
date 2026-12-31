using Frappe.Branches.Application.Attention;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Rosters;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.SettleBranches;

internal sealed class SettleBranchesHandler(
    IRosterRepository rosters,
    BranchDays days,
    BranchWatch watch,
    ICurrentPrincipal caller
) : ICommandHandler<SettleBranches, Result>
{
    public async ValueTask<Result> Handle(SettleBranches command, CancellationToken cancellationToken)
    {
        // It holds branches and then what they need, and whoever looks at a business that changed does so the other way
        // round.
        if (!await rosters.HoldIfThereAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken))
            return Result.Success;

        var ended = await days.SettleEndedAsync(command.AsOf, cancellationToken);
        if (ended.IsFailure)
            return ended.Error;

        return await watch.LookAsync(command.AsOf, cancellationToken);
    }
}
