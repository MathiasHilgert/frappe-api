using System.Text.Json.Serialization;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Branches.SetLastDay.SetLastDay;

namespace Frappe.Branches.Presentation.Branches.SetLastDay;

/// <summary>The last day a branch serves.</summary>
/// <param name="Date">The day of work, with its small hours. After it, the branch is closed for good.</param>
/// <param name="Reason">Why, for whoever runs the platform: a code of <c>/v1/branch-options</c>. No customer sees
/// it.</param>
internal sealed record SetLastDayRequest(
    [property: JsonRequired] DateOnly Date,
    [property: MapsTo<ClosingReasonCode>] string Reason
)
{
    public Result<Command> ToCommand(BranchId id)
    {
        var v = new RequestValidator();
        var reason = v.Field("reason", ClosingReasonCode.Create(Reason));
        return v.Build(() => new Command(id, Date, reason));
    }
}
