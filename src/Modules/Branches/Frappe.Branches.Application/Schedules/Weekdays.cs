namespace Frappe.Branches.Application.Schedules;

internal static class Weekdays
{
    public static Weekday Of(DayOfWeek day) => Enum.Parse<Weekday>(day.ToString());

    /// <summary>None when it is none of the seven.</summary>
    public static DayOfWeek? Read(Weekday weekday) =>
        Enum.IsDefined(weekday) ? Enum.Parse<DayOfWeek>(weekday.ToString()) : null;
}
