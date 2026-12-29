using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Attention.LookAtBranches;

internal sealed class LookAtBranchesHandler(BranchWatch watch, TimeProvider time)
    : ICommandHandler<LookAtBranches, Result>
{
    public async ValueTask<Result> Handle(LookAtBranches command, CancellationToken cancellationToken) =>
        await watch.LookAsync(time.GetUtcNow(), cancellationToken);
}
