using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.HideAddress;

internal sealed class HideAddressHandler(IBranchRepository branches, BranchDays days, TimeProvider time)
    : ICommandHandler<HideAddress, Result>
{
    public async ValueTask<Result> Handle(HideAddress command, CancellationToken cancellationToken)
    {
        // It depends on nothing that was read, so it waits for whoever is editing it and never fails because of them.
        if (await branches.HoldAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        var now = time.GetUtcNow();
        var settled = await days.SettleAsync(branch, now, cancellationToken);
        if (settled.IsFailure)
            return settled;

        branch.HideAddress(now);
        return Result.Success;
    }
}
