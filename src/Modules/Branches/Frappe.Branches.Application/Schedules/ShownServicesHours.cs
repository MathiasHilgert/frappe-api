using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>What each way of serving has of its own; none of the ones that follow the branch in everything.</summary>
internal sealed record ShownServicesHours(
    ShownServiceHours? EatIn,
    ShownServiceHours? Pickup,
    ShownServiceHours? Delivery
)
{
    public static ShownServicesHours Of(IReadOnlyDictionary<Service, ServiceHours> services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new(One(Service.EatIn), One(Service.Pickup), One(Service.Delivery));

        ShownServiceHours? One(Service service) =>
            services.TryGetValue(service, out var own) ? ShownServiceHours.Of(own) : null;
    }
}
