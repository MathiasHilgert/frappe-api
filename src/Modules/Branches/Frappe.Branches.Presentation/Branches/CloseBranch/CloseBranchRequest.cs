using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Branches.CloseBranch.CloseBranch;

namespace Frappe.Branches.Presentation.Branches.CloseBranch;

/// <summary>Why a branch closes for good.</summary>
/// <param name="Reason">Why, for whoever runs the platform: a code of <c>/v1/branch-options</c>. No customer sees
/// it.</param>
internal sealed record CloseBranchRequest([property: MapsTo<ClosingReasonCode>] string Reason)
{
    public Result<Command> ToCommand(BranchId id)
    {
        var v = new RequestValidator();
        var reason = v.Field("reason", ClosingReasonCode.Create(Reason));
        return v.Build(() => new Command(id, reason));
    }
}
