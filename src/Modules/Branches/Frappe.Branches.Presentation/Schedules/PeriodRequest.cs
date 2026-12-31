using System.Text.Json.Serialization;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Schedules;

/// <summary>What a branch does some days in a row.</summary>
/// <param name="FirstDay">The first day of work.</param>
/// <param name="LastDay">The last one. None for a closure that nobody knows when ends.</param>
/// <param name="Hours">Its own week, whole. None when it is closed.</param>
/// <param name="Reason">Why it is closed: a code of <c>/v1/branch-options</c>.</param>
internal sealed record PeriodRequest(
    [property: JsonRequired] DateOnly FirstDay,
    DateOnly? LastDay = null,
    HoursRequest? Hours = null,
    [property: MapsTo<ClosingReasonCode>] string? Reason = null
)
{
    public Result<Period> Read(PeriodId id)
    {
        var v = new RequestValidator();
        var hours = Hours is null ? null : v.Field("hours", Hours.Read());
        ClosingReasonCode? reason = Reason is null ? null : v.Field("reason", ReasonOf(Reason));
        var read = v.Build(() => (hours, reason));
        if (read.IsFailure)
            return read.Error;

        var period = v.Field("lastDay", Period.Create(id, FirstDay, LastDay, hours, reason));
        return v.Build(() => period);
    }

    private Result<ClosingReasonCode> ReasonOf(string reason) =>
        Hours is null ? ClosingReasonCode.Create(reason) : ClosingReasonCode.NotExpected;
}
