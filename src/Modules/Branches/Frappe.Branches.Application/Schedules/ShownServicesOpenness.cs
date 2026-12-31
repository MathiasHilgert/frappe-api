using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Application.Schedules;

/// <summary>Whether each way of serving is open. One that is not offered is closed, and says so.</summary>
internal sealed record ShownServicesOpenness(ShownOpenness EatIn, ShownOpenness Pickup, ShownOpenness Delivery)
{
    public static ShownServicesOpenness Of(Func<Service, ShownOpenness> show)
    {
        ArgumentNullException.ThrowIfNull(show);
        return new(show(Service.EatIn), show(Service.Pickup), show(Service.Delivery));
    }
}
