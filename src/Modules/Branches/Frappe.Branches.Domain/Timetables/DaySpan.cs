namespace Frappe.Branches.Domain.Timetables;

/// <summary>Some days in a row; with no last one, every day from the first on.</summary>
internal sealed record DaySpan(DateOnly First, DateOnly? Last)
{
    /// <summary>Whether one of them is that day of the week.</summary>
    public bool Has(DayOfWeek weekday)
    {
        var next = First.DayNumber + (((int)weekday - (int)First.DayOfWeek + 7) % 7);
        return next <= (Last ?? DateOnly.MaxValue).DayNumber;
    }
}
