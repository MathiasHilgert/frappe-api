using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Rosters;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches;

/// <summary>
/// Whether one more branch fits in the business. Opening one again does not ask here: that one may be counted already.
/// </summary>
internal sealed class BranchCapacity(
    IRosterRepository rosters,
    BranchDays days,
    ICurrentPrincipal caller,
    TimeProvider time
)
{
    /// <summary>
    /// Holds the roster until the work ends, so two who create at the same time take turns and never pass the maximum. The
    /// ones whose last day ended leave their place, though nobody wrote it down until now.
    /// </summary>
    /// <returns>The instant it was judged at, once it was its turn: the new branch starts then.</returns>
    public async ValueTask<Result<DateTimeOffset>> CheckForCreationAsync(CancellationToken cancellationToken)
    {
        var limit = await rosters.HoldAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken);
        var now = time.GetUtcNow();
        var ended = await days.SettleEveryEndedAsync(now, cancellationToken);
        if (ended.IsFailure)
            return ended.Error;

        return await rosters.CountAsync(cancellationToken) - ended.Value >= limit
            ? BranchErrors.LimitReached(limit)
            : now;
    }
}
