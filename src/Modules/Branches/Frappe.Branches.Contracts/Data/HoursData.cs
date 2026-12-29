namespace Frappe.Branches.Contracts.Data;

/// <summary>When a branch is open in a normal week.</summary>
/// <param name="Week">From Monday to Sunday, also the days it is closed.</param>
/// <param name="LastOrderMinutes">How many minutes before it closes it takes the last order.</param>
/// <param name="Services">The ways of serving that have something of their own.</param>
/// <param name="Moments">Breakfast, lunch and the rest, when somebody said them.</param>
public sealed record HoursData(
    IReadOnlyList<DayData> Week,
    int LastOrderMinutes,
    IReadOnlyList<ServiceHoursData> Services,
    IReadOnlyList<MomentData> Moments
);
