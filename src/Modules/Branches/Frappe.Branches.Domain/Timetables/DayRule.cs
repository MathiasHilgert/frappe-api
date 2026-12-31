namespace Frappe.Branches.Domain.Timetables;

/// <summary>
/// From a day on, in which time zone the branch is and at what hour of the next day its day of work ends.
/// </summary>
internal sealed record DayRule(DateOnly From, LocalZone Zone, TimeOnly EndsAt)
{
    /// <summary>What a branch has until it says another hour.</summary>
    public static readonly TimeOnly UsualEnd = new(5, 0);

    /// <summary>After it, whoever sells at lunch would be in the middle of two days.</summary>
    public static readonly TimeOnly LatestEnd = new(12, 0);

    /// <summary>The instant that a day of work under this rule ends.</summary>
    public DateTimeOffset EndOf(DateOnly day) => Zone.InstantOf(day.AddDays(1), (EndsAt.Hour * 60) + EndsAt.Minute);
}
