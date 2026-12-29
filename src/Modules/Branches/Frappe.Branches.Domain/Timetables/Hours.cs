using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>The hours of a branch in a normal week, and the ones each way of serving has of its own.</summary>
internal sealed record Hours(Week Week, LastOrder LastOrder, IReadOnlyDictionary<Service, ServiceHours> Services)
{
    /// <summary>The ways of serving that do not follow the hours of the branch.</summary>
    public IEnumerable<Service> WithTheirOwn =>
        Services.Where(service => service.Value.Week is not null).Select(service => service.Key).Order();

    /// <summary>The week of a way of serving, or of the branch when none is said.</summary>
    public Week WeekOf(Service? service) => OwnOf(service)?.Week ?? Week;

    /// <summary>The last order of a way of serving, or of the branch when none is said.</summary>
    public LastOrder LastOrderOf(Service? service) => OwnOf(service)?.LastOrder ?? LastOrder;

    /// <summary>The shifts that a day of work with this end would cut, and where each one is.</summary>
    public IEnumerable<LoadedShift> CutBy(TimeOnly dayEnd) =>
        from service in WithTheirOwn.Select(service => (Service?)service).Prepend(null)
        from day in Week.Days
        from shift in WeekOf(service)[day].CutBy(dayEnd)
        select new LoadedShift(shift, day.ToString(), service);

    private ServiceHours? OwnOf(Service? service) => service is { } one ? Services.GetValueOrDefault(one) : null;
}
