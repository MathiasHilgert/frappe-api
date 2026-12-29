using Frappe.Branches.Application.Attention;
using Frappe.Branches.Application.Ports;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.SettleBranches;

internal sealed class SettleBranchesHandler(IBranchRepository branches, BranchDays days, BranchWatch watch)
    : ICommandHandler<SettleBranches, Result>
{
    // One transaction, so a bounded batch: what is left waits for the next tick.
    private const int BatchSize = 50;

    public async ValueTask<Result> Handle(SettleBranches command, CancellationToken cancellationToken)
    {
        // Nowhere is it a later day than one after the one of UTC, and that one has not ended there.
        var today = DateOnly.FromDateTime(command.AsOf.UtcDateTime);
        var ending = await branches.HoldEndingAsync(today, BatchSize, cancellationToken);
        await days.SettleAsync(ending, command.AsOf, cancellationToken);
        return await watch.LookAsync(command.AsOf, cancellationToken);
    }
}
