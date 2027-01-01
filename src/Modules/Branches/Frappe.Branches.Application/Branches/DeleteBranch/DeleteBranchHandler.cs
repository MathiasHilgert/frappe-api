using Frappe.Branches.Application.Descriptions;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Rosters;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.DeleteBranch;

internal sealed class DeleteBranchHandler(
    IBranchRepository branches,
    IBranchProfileRepository profiles,
    IRosterRepository rosters,
    DescriptionTranslator translator,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<DeleteBranch, Result>
{
    public async ValueTask<Result> Handle(DeleteBranch command, CancellationToken cancellationToken)
    {
        // The schedule goes with it, and whoever answers a holiday holds that one and names the branch: they take turns
        // here.
        await rosters.HoldAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken);
        if (await branches.HoldAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        var deleted = branch.Delete(time.GetUtcNow());
        if (deleted.IsFailure)
            return deleted;

        if (await profiles.HoldAsync(branch.Id, cancellationToken) is { Description: { } gone } profile)
            translator.Withdraw(profile, gone);

        branches.Remove(branch);
        return Result.Success;
    }
}
