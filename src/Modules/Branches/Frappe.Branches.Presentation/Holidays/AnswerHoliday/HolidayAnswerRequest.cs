using System.Text.Json.Serialization;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Timetables;
using Frappe.Branches.Presentation.Schedules;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Branches.Application.Holidays.AnswerHoliday.AnswerHoliday;

namespace Frappe.Branches.Presentation.Holidays.AnswerHoliday;

/// <summary>What some branches do on a holiday. Its three names are the ones of <c>branch-holidays</c>.</summary>
/// <param name="Calendar">The country or the division whose calendar lists it.</param>
/// <param name="Key">Its key in that calendar.</param>
/// <param name="Date">The day it is kept.</param>
/// <param name="BranchIds">The branches: 50 at most.</param>
/// <param name="Answer">
/// Whether they open <c>asUsual</c>, with the hours of that day also when they change later; are <c>closed</c>; or have
/// <c>otherHours</c>.
/// </param>
/// <param name="Hours">When they open that day, only for other hours.</param>
/// <param name="Services">What each way of serving has of its own that day.</param>
/// <param name="Replaces">
/// Whether it takes the place of what somebody loaded that day by hand, or for another holiday. If not, that branch is
/// left as it is and answers <c>alreadyHasOne</c>: nobody loses those hours without being told.
/// </param>
internal sealed record HolidayAnswerRequest(
    [property: JsonRequired] string Calendar,
    [property: JsonRequired] string Key,
    [property: JsonRequired] DateOnly Date,
    IReadOnlyList<Guid> BranchIds,
    [property: JsonRequired] HolidayAnswer Answer,
    DayRequest? Hours = null,
    ServicesDayRequest? Services = null,
    bool Replaces = false
)
{
    public Result<Command> ToCommand()
    {
        var v = new RequestValidator();
        var branches = GroupRequest.Read(v, BranchIds);
        var answer = v.Field("answer", Enum.IsDefined(Answer) ? Result.Of(Answer) : HolidayErrors.AnswerUnknown);
        var plan = ReadPlan(v);
        return v.Build(() =>
            new Command(
                new Holiday(Calendar ?? string.Empty, Key ?? string.Empty, Date),
                branches,
                answer,
                plan,
                GroupRequest.LoadingOf(Replaces)
            )
        );
    }

    private DayPlan? ReadPlan(RequestValidator v)
    {
        if (Answer is not HolidayAnswer.OtherHours)
        {
            if (Hours is not null || Services is not null)
                v.Field("hours", Result.Failure<DayPlan>(HolidayErrors.HoursNotExpected));

            return Answer is HolidayAnswer.Closed ? DayPlan.Closed : null;
        }

        if (Hours is null)
            return v.Field("hours", Result.Failure<DayPlan>(HolidayErrors.HoursNeeded));

        // One that opens for nothing is closed, and is said so.
        var date = v.Query(new SpecialDateRequest(Hours, Services).Read(Date));
        return date is { Plan.IsClosed: true }
            ? v.Field("hours", Result.Failure<DayPlan>(HolidayErrors.HoursNeeded))
            : date?.Plan;
    }
}
