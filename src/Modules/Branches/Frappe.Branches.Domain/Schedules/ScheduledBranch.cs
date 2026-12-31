namespace Frappe.Branches.Domain.Schedules;

/// <summary>
/// What the rules of a schedule ask of its branch. Each one is said with its name, so nobody takes one for the other.
/// </summary>
internal sealed record ScheduledBranch
{
    /// <summary>
    /// Whether it is a food truck: it is open only at its stops, and a date or a period only closes it.
    /// </summary>
    public required bool HasStops { get; init; }

    /// <summary>Whether it works: it keeps hours on some day, and others hear of what changes.</summary>
    public required bool IsInService { get; init; }
}
