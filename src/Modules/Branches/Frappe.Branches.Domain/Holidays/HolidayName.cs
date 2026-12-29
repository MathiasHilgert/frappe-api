namespace Frappe.Branches.Domain.Holidays;

/// <summary>What tells a holiday from the others, from year to year. The same key may be of two places.</summary>
/// <param name="Calendar">The country or the division whose calendar lists it, by its code.</param>
/// <param name="Key">Its key in that calendar.</param>
internal sealed record HolidayName(string Calendar, string Key)
{
    public const int MaxCalendar = 40;
    public const int MaxKey = 80;
}
