namespace Frappe.Branches.Application.Schedules;

/// <summary>A stop of every week.</summary>
/// <param name="Weekday">Its day.</param>
/// <param name="From">The first day of work it counts.</param>
/// <param name="Until">The last one; none when nobody ended it.</param>
/// <param name="Cancelled">The days to come that it does not go.</param>
internal sealed record ShownRepetition(
    Weekday Weekday,
    DateOnly From,
    DateOnly? Until,
    IReadOnlyList<DateOnly> Cancelled
);
