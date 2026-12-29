using System.Text.Json.Serialization;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Schedules.LoadPeriod.LoadPeriod;

namespace Frappe.Branches.Presentation.Schedules.LoadPeriod;

/// <summary>What several branches do some days in a row.</summary>
/// <param name="BranchIds">The branches: 50 at most.</param>
/// <param name="FirstDay">The first day of work.</param>
/// <param name="LastDay">The last one. None for a closure that nobody knows when ends.</param>
/// <param name="Hours">Their own week, whole. None when they are closed.</param>
/// <param name="Reason">Why they are closed: a code of <c>/v1/branch-options</c>.</param>
/// <param name="Replaces">
/// Whether it takes the place of the periods a branch already has on those days: what they say of the other days stays. If not,
/// that branch is left as it is.
/// </param>
internal sealed record PeriodOfBranchesRequest(
    IReadOnlyList<Guid> BranchIds,
    [property: JsonRequired] DateOnly FirstDay,
    DateOnly? LastDay = null,
    HoursRequest? Hours = null,
    [property: MapsTo<ClosingReasonCode>] string? Reason = null,
    bool Replaces = false
)
{
    public Result<Command> ToCommand()
    {
        var v = new RequestValidator();
        var branches = GroupRequest.Read(v, BranchIds);
        var period = v.Query(new PeriodRequest(FirstDay, LastDay, Hours, Reason).Read(PeriodId.New()));
        return v.Build(() => new Command(branches, period, GroupRequest.LoadingOf(Replaces)));
    }
}
