using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.PauseBranch;

internal sealed class PauseBranchHandler(LiveChanges changes, ClosingReasons reasons)
    : ICommandHandler<PauseBranch, Result<LiveChangeResponse>>
{
    public async ValueTask<Result<LiveChangeResponse>> Handle(PauseBranch command, CancellationToken cancellationToken)
    {
        if (await reasons.RefusalOfAsync(command.Reason, cancellationToken) is { } refused)
            return refused;

        return await changes.StartAsync(
            command.BranchId,
            command.Scope,
            isOpen: false,
            command.Until,
            command.Reason,
            cancellationToken
        );
    }
}
