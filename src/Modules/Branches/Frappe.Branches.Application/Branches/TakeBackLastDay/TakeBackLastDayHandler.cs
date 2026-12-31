using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.TakeBackLastDay;

internal sealed class TakeBackLastDayHandler(IBranchRepository branches, BranchDays days, TimeProvider time)
    : ICommandHandler<TakeBackLastDay, Result>
{
    public async ValueTask<Result> Handle(TakeBackLastDay command, CancellationToken cancellationToken)
    {
        if (await branches.HoldAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        var now = time.GetUtcNow();
        return branch.TakeBackLastDay(await days.TodayOfAsync(branch, now, cancellationToken), now);
    }
}
