using System.Globalization;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>From one hour to another, as <c>19:00</c> and <c>01:00</c>.</summary>
/// <param name="From">When it opens. It is of the day it opens.</param>
/// <param name="To">When it closes: on the next day when it is not after the other one.</param>
internal sealed record ShownShift(string From, string To)
{
    public static ShownShift Of(Shift shift) => new(Text(shift.From), Text(shift.To));

    /// <summary>An hour as everybody of this module writes it.</summary>
    public static string Text(TimeOnly hour) => hour.ToString("HH:mm", CultureInfo.InvariantCulture);
}
