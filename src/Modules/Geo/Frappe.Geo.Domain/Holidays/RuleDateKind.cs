namespace Frappe.Geo.Domain.Holidays;

/// <summary>The kinds of date a rule knows. A new rule of one of these kinds is a change of data, not of code.</summary>
internal enum RuleDateKind
{
    /// <summary>The same day and month every year.</summary>
    Fixed,

    /// <summary>The nth weekday of a month, or the last one when the week is negative.</summary>
    NthWeekday,

    /// <summary>A number of days from Western Easter Sunday.</summary>
    Easter,

    /// <summary>A day of the Hebrew calendar, months counted as in a common year: Tishri is 1, Adar 6, Nisan 7.</summary>
    Hebrew,

    /// <summary>A day of the Islamic calendar, as the Umm al-Qura tables give it.</summary>
    Islamic,
}
