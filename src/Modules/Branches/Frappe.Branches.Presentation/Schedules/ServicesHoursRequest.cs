using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Schedules;

/// <summary>What each way of serving has of its own. One that is not said follows the branch in everything.</summary>
internal sealed record ServicesHoursRequest(
    ServiceHoursRequest? EatIn = null,
    ServiceHoursRequest? Pickup = null,
    ServiceHoursRequest? Delivery = null
)
{
    public Result<IReadOnlyDictionary<Service, ServiceHours>> Read()
    {
        var v = new RequestValidator();
        Dictionary<Service, ServiceHours> services = [];
        Add("eatIn", Service.EatIn, EatIn);
        Add("pickup", Service.Pickup, Pickup);
        Add("delivery", Service.Delivery, Delivery);
        return v.Build<IReadOnlyDictionary<Service, ServiceHours>>(() => services);

        void Add(string name, Service service, ServiceHoursRequest? request)
        {
            // One that says nothing is as one that is not there.
            if (request is { Week: not null } or { LastOrderMinutes: not null })
                services[service] = v.Field(name, request.Read());
        }
    }
}
