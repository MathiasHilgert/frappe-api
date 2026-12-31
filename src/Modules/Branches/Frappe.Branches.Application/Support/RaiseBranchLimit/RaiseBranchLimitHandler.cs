using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Rosters;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Support.RaiseBranchLimit;

internal sealed class RaiseBranchLimitHandler(IRosterRepository rosters, ICurrentPrincipal caller)
    : ICommandHandler<RaiseBranchLimit, Result>
{
    public async ValueTask<Result> Handle(RaiseBranchLimit command, CancellationToken cancellationToken)
    {
        var roster = await rosters.GetHeldAsync(new RosterId(caller.TenantId!.Value.Value), cancellationToken);
        roster.RaiseTo(command.Maximum);
        return Result.Success;
    }
}
