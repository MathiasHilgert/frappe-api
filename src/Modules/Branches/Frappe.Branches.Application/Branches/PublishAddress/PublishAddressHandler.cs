using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.PublishAddress;

internal sealed class PublishAddressHandler(IBranchRepository branches, TimeProvider time)
    : ICommandHandler<PublishAddress, Result>
{
    public async ValueTask<Result> Handle(PublishAddress command, CancellationToken cancellationToken)
    {
        if (await branches.GetAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        branch.PublishAddress(time.GetUtcNow());
        return Result.Success;
    }
}
