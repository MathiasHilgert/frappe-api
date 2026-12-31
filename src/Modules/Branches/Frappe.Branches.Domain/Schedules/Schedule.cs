using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Schedules;

/// <summary>
/// Everything about the time of a branch, whose id it has. It is apart from what the branch says of itself, with a version of its own, so
/// whoever changes the hours of a Saturday never stops whoever writes the description.
/// </summary>
[AuditReadBy(BranchPermissions.View)]
internal sealed class Schedule : AggregateRoot<BranchId>
{
    private readonly List<DayRule> _rules = [];

    private Schedule(BranchId id)
        : base(id) { }

    /// <summary>In which zone it is and when its day of work ends, each from a day on.</summary>
    public IReadOnlyList<DayRule> Rules => _rules;

    /// <summary>The one of its city, from the last rule on.</summary>
    public LocalZone Zone => _rules.MaxBy(rule => rule.From)!.Zone;

    /// <summary>The one of a new branch: no hours yet, in the zone of its city and with the usual end of the day.</summary>
    public static Schedule Of(BranchId branch, LocalZone zone, DateTimeOffset now)
    {
        var schedule = new Schedule(branch);
        schedule._rules.Add(new(DateOnly.FromDateTime(zone.ClockAt(now)), zone, DayRule.UsualEnd));
        return schedule;
    }
}
