using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Schedules;

/// <summary>What a branch does on a date, whole.</summary>
/// <param name="Hours">When the branch is open on it.</param>
/// <param name="Services">What each way of serving has of its own. When the date is open, every one that has its own
/// hours says it.</param>
/// <param name="Reason">Why it is closed: a code of <c>/v1/branch-options</c>.</param>
internal sealed record SpecialDateRequest(
    DayRequest Hours,
    ServicesDayRequest? Services = null,
    [property: MapsTo<ClosingReasonCode>] string? Reason = null
)
{
    public Result<SpecialDate> Read(DateOnly date)
    {
        var v = new RequestValidator();
        var hours = v.Field("hours", Hours?.Read() ?? TimetableErrors.DayInvalid);
        var services = Services is null ? new Dictionary<Service, DayHours>() : v.Field("services", Services.Read());
        var plan = v.Build(() => new DayPlan(hours, services));
        ClosingReasonCode? reason = Reason is null ? null : v.Field("reason", ReasonOf(plan));
        return v.Build(() => new SpecialDate(date, plan.Value, reason));
    }

    /// <summary>What is open on some way of serving has no reason to be closed.</summary>
    private Result<ClosingReasonCode> ReasonOf(Result<DayPlan> plan) =>
        plan.IsSuccess && !plan.Value.IsClosed ? ClosingReasonCode.NotExpected : ClosingReasonCode.Create(Reason);
}
