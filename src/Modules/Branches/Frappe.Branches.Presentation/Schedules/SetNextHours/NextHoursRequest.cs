using System.Text.Json.Serialization;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Schedules.SetNextHours;

/// <summary>The normal week from a day to come on.</summary>
/// <param name="From">The first day of work it counts for: tomorrow or later.</param>
/// <param name="Hours">The week, whole.</param>
internal sealed record NextHoursRequest([property: JsonRequired] DateOnly From, HoursRequest Hours)
{
    public Result<NextHours> Read()
    {
        var v = new RequestValidator();
        var hours = v.Field("hours", Hours?.Read() ?? TimetableErrors.DaysMissing);
        return v.Build(() => new NextHours(hours, From));
    }
}
