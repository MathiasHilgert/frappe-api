using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.DeleteBranch;

internal sealed class DeleteBranchHandler(IBranchRepository branches, TimeProvider time)
    : ICommandHandler<DeleteBranch, Result>
{
    public async ValueTask<Result> Handle(DeleteBranch command, CancellationToken cancellationToken)
    {
        if (await branches.GetAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        var deleted = branch.Delete(time.GetUtcNow());
        if (deleted.IsSuccess)
            branches.Remove(branch);

        return deleted;
    }
}
