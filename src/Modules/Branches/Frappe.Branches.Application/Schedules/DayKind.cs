namespace Frappe.Branches.Application.Schedules;

/// <summary>
/// How a day is said. Closed and all day are words, and never a pair of hours. The numbers are apart, so two words that
/// are sent at once add up to none of them, and are refused.
/// </summary>
internal enum DayKind
{
    /// <summary>It does not open.</summary>
    Closed = 1,

    /// <summary>From where the day of work before it ends to its own end.</summary>
    AllDay = 2,

    /// <summary>It opens and closes, once or more.</summary>
    Shifts = 4,
}
