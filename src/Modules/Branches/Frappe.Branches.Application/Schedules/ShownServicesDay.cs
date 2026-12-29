using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>What each way of serving has of its own on a date; none of the ones that follow the branch.</summary>
internal sealed record ShownServicesDay(ShownDay? EatIn, ShownDay? Pickup, ShownDay? Delivery)
{
    public static ShownServicesDay Of(IReadOnlyDictionary<Service, DayHours> services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new(One(Service.EatIn), One(Service.Pickup), One(Service.Delivery));

        ShownDay? One(Service service) => services.TryGetValue(service, out var own) ? ShownDay.Of(own) : null;
    }
}
