using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Schedules;

/// <summary>When a branch is open in a normal week, whole, with the names it is read with.</summary>
/// <param name="Week">The hours of the branch.</param>
/// <param name="LastOrderMinutes">How many minutes before it closes it takes the last order.</param>
/// <param name="Services">What each way of serving has of its own.</param>
internal sealed record HoursRequest(WeekRequest Week, int LastOrderMinutes = 0, ServicesHoursRequest? Services = null)
{
    public Result<Hours> Read()
    {
        var v = new RequestValidator();
        var week = v.Field("week", Week?.Read() ?? TimetableErrors.DaysMissing);
        var lastOrder = v.Field("lastOrderMinutes", LastOrder.Create(LastOrderMinutes));
        var services = Services is null
            ? new Dictionary<Service, ServiceHours>()
            : v.Field("services", Services.Read());
        return v.Build(() => new Hours(week, lastOrder, services));
    }
}
