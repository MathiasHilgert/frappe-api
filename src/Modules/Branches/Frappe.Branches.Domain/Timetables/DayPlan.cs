using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>What is open on one date, whole: it never mixes with the ones of a normal week.</summary>
/// <param name="Branch">The hours of the branch.</param>
/// <param name="Services">The ones of each way of serving that has others that day.</param>
internal sealed record DayPlan(DayHours Branch, IReadOnlyDictionary<Service, DayHours> Services)
{
    /// <summary>Nothing is open, in any way of serving.</summary>
    public static DayPlan Closed { get; } = new(DayHours.Closed, new Dictionary<Service, DayHours>());

    public bool IsClosed => Branch.IsClosed && Services.Values.All(hours => hours.IsClosed);

    /// <summary>The hours of a way of serving, or of the branch when none is said.</summary>
    public DayHours HoursOf(Service? service) =>
        service is { } one && Services.TryGetValue(one, out var own) ? own : Branch;

    /// <summary>The shifts that a day of work with these limits would cut.</summary>
    public IEnumerable<LoadedShift> CutBy(DayLimits limits, string day) =>
        from service in Services.Keys.Order().Select(service => (Service?)service).Prepend(null)
        from shift in HoursOf(service).CutBy(limits)
        select new LoadedShift(shift, day, service);

    public bool Equals(DayPlan? other) =>
        other is not null
        && Branch.Equals(other.Branch)
        && Services.Count == other.Services.Count
        && Services.All(own => other.Services.TryGetValue(own.Key, out var others) && own.Value.Equals(others));

    public override int GetHashCode() => HashCode.Combine(Branch, Services.Count);
}
