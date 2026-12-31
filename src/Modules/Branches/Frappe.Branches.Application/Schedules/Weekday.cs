namespace Frappe.Branches.Application.Schedules;

/// <summary>
/// A day of the week, as a client writes it. Each one has a bit of its own, so two that are written at once are none of
/// them.
/// </summary>
internal enum Weekday
{
    Monday = 1,
    Tuesday = 2,
    Wednesday = 4,
    Thursday = 8,
    Friday = 16,
    Saturday = 32,
    Sunday = 64,
}
