using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.OpenBranchNow;

internal sealed class OpenBranchNowHandler(LiveChanges changes)
    : ICommandHandler<OpenBranchNow, Result<LiveChangeResponse>>
{
    public async ValueTask<Result<LiveChangeResponse>> Handle(
        OpenBranchNow command,
        CancellationToken cancellationToken
    )
    {
        return await changes.StartAsync(
            command.BranchId,
            command.Scope,
            isOpen: true,
            command.Until,
            reason: null,
            cancellationToken
        );
    }
}
