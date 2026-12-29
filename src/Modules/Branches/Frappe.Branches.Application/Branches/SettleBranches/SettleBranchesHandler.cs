using Frappe.Branches.Application.Attention;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.SettleBranches;

internal sealed class SettleBranchesHandler(BranchDays days, BranchWatch watch)
    : ICommandHandler<SettleBranches, Result>
{
    public async ValueTask<Result> Handle(SettleBranches command, CancellationToken cancellationToken)
    {
        await days.SettleEndedAsync(command.AsOf, cancellationToken);
        return await watch.LookAsync(command.AsOf, cancellationToken);
    }
}
