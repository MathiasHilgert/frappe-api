using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Rosters;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.ReopenBranch;

internal sealed class ReopenBranchHandler(
    IRosterRepository rosters,
    IBranchRepository branches,
    BranchDays days,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<ReopenBranch, Result>
{
    public async ValueTask<Result> Handle(ReopenBranch command, CancellationToken cancellationToken)
    {
        // It counts again, so it takes its turn with whoever creates one: the roster is held first, always.
        var limit = await rosters.HoldAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken);
        if (await branches.HoldAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        var now = time.GetUtcNow();
        var others = await days.SettleOthersAsync(branch.Id, now, cancellationToken);
        if (others.IsFailure)
            return others;

        var isCounted = branch.ClosedForGoodAt is null;
        var settled = await days.SettleAsync(branch, now, cancellationToken);
        if (settled.IsFailure)
            return settled;

        var reopened = branch.Reopen(command.Name, now);
        if (reopened.IsFailure)
            return reopened;

        return await rosters.CountAsync(cancellationToken) - (isCounted ? 1 : 0) >= limit
            ? BranchErrors.LimitReached(limit)
            : Result.Success;
    }
}
