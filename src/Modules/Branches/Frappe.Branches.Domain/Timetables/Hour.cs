using System.Globalization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>What a clock on the wall shows, as people write it: <c>09:30</c>.</summary>
internal static class Hour
{
    private const string Format = "HH:mm";

    /// <summary>In that way only: 24:00 is read as the midnight before, and somebody meant the one after.</summary>
    public static Result<TimeOnly> Create(string? value) =>
        TimeOnly.TryParseExact(value, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var hour)
        && string.Equals(hour.ToString(Format, CultureInfo.InvariantCulture), value, StringComparison.Ordinal)
            ? hour
            : TimetableErrors.HourInvalid;
}
