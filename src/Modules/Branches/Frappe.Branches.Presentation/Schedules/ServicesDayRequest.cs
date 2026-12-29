using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Presentation.Schedules;

/// <summary>What each way of serving has of its own on a date. One that is not said follows the branch.</summary>
internal sealed record ServicesDayRequest(
    DayRequest? EatIn = null,
    DayRequest? Pickup = null,
    DayRequest? Delivery = null
)
{
    public Result<IReadOnlyDictionary<Service, DayHours>> Read()
    {
        var v = new RequestValidator();
        Dictionary<Service, DayHours> services = [];
        Add("eatIn", Service.EatIn, EatIn);
        Add("pickup", Service.Pickup, Pickup);
        Add("delivery", Service.Delivery, Delivery);
        return v.Build<IReadOnlyDictionary<Service, DayHours>>(() => services);

        void Add(string name, Service service, DayRequest? request)
        {
            if (request is not null)
                services[service] = v.Field(name, request.Read());
        }
    }
}
