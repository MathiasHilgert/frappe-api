using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Schedules;

/// <summary>What a way of serving has of its own. What is not said is the one of the branch.</summary>
/// <param name="Week">Its own week, which may go beyond the hours of the branch.</param>
/// <param name="LastOrderMinutes">How many minutes before it closes it takes the last order.</param>
internal sealed record ServiceHoursRequest(WeekRequest? Week = null, int? LastOrderMinutes = null)
{
    public Result<ServiceHours> Read()
    {
        var v = new RequestValidator();
        var week = Week is null ? null : v.Field("week", Week.Read());
        var lastOrder = LastOrderMinutes is { } minutes ? v.Field("lastOrderMinutes", LastOrder.Create(minutes)) : null;
        return v.Build(() => new ServiceHours(week, lastOrder));
    }
}
