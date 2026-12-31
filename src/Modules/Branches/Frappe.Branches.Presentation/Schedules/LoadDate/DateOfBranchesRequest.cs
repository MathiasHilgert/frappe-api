using System.Text.Json.Serialization;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Schedules.LoadDate.LoadDate;

namespace Frappe.Branches.Presentation.Schedules.LoadDate;

/// <summary>What several branches do on a date.</summary>
/// <param name="BranchIds">The branches: 50 at most.</param>
/// <param name="Date">The day of work, with its small hours.</param>
/// <param name="Hours">When they are open on it.</param>
/// <param name="Services">What each way of serving has of its own.</param>
/// <param name="Reason">Why they are closed: a code of <c>/v1/branch-options</c>.</param>
/// <param name="Replaces">Whether it takes the place of what a branch already has that day. If not, that branch is left
/// as it is.</param>
internal sealed record DateOfBranchesRequest(
    IReadOnlyList<Guid> BranchIds,
    [property: JsonRequired] DateOnly Date,
    DayRequest Hours,
    ServicesDayRequest? Services = null,
    [property: MapsTo<ClosingReasonCode>] string? Reason = null,
    bool Replaces = false
)
{
    public Result<Command> ToCommand()
    {
        var v = new RequestValidator();
        var branches = GroupRequest.Read(v, BranchIds);
        var date = v.Query(new SpecialDateRequest(Hours, Services, Reason).Read(Date));
        return v.Build(() => new Command(branches, date, GroupRequest.LoadingOf(Replaces)));
    }
}
