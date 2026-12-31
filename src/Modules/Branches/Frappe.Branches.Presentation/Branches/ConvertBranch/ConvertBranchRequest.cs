using System.Text.Json.Serialization;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Timetables;
using Frappe.Branches.Presentation.Schedules;
using Frappe.Branches.Presentation.Stops;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Branches.ConvertBranch.ConvertBranch;

namespace Frappe.Branches.Presentation.Branches.ConvertBranch;

/// <summary>What a branch is from now on, with what it needs for it.</summary>
/// <param name="Type">A code of <c>/v1/branch-options</c>. The rest of the changes of type are of <c>PATCH</c>.</param>
/// <param name="ExpectedScheduleVersion">The version of the schedule that was read: a stop is never lost without being
/// told.</param>
/// <param name="Stop">Where a food truck begins to go.</param>
/// <param name="Address">Where what stops being one is. Nobody else sees it until it is published.</param>
/// <param name="Hours">When what stops being one opens.</param>
/// <param name="Confirms">
/// Whether it is right to lose what does not come back: its address and its hours, or the stops it still goes to.
/// Without it the answer says what is lost.
/// </param>
internal sealed record ConvertBranchRequest(
    [property: MapsTo<BranchTypeCode>] string Type,
    [property: JsonRequired] long ExpectedScheduleVersion,
    StopRequest? Stop = null,
    AddressRequest? Address = null,
    HoursRequest? Hours = null,
    bool Confirms = false
)
{
    public Result<Command> ToCommand(BranchId id)
    {
        var v = new RequestValidator();
        var type = v.Field("type", BranchTypeCode.Create(Type));
        var stop = Stop is null ? null : v.Field("stop", Stop.Read(StopId.New()));
        var at = Address is null ? null : v.Field("address", Address.Read());
        var hours = Hours is null ? null : v.Field("hours", Hours.Read());
        return v.Build(() =>
            new Command(
                id,
                type,
                new(ExpectedScheduleVersion),
                stop,
                at?.Address,
                at?.Locality,
                hours,
                (Stop?.ConfirmsDistance ?? false) || (at?.ConfirmsDistance ?? false),
                Confirms
            )
        );
    }

    // It may be somebody's home.
    public override string ToString() => nameof(ConvertBranchRequest);
}
