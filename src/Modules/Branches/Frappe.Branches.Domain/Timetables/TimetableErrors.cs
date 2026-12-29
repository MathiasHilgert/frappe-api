using System.Globalization;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

internal static class TimetableErrors
{
    public const string NotWholeMinutesCode = "branches.schedule.not_whole_minutes";
    public const string NoLengthCode = "branches.schedule.shift_has_no_length";
    public const string NoShiftsCode = "branches.schedule.no_shifts";
    public const string TooManyShiftsCode = "branches.schedule.too_many_shifts";
    public const string OverlapCode = "branches.schedule.shifts_overlap";
    public const string DaysMissingCode = "branches.schedule.days_missing";
    public const string LastOrderCode = "branches.schedule.last_order_invalid";
    public const string PastDayEndCode = "branches.schedule.past_day_end";
    public const string DayEndCrossesCode = "branches.schedule.day_end_crosses";
    public const string ServicesMissingCode = "branches.schedule.services_missing";
    public const string PeriodOrderCode = "branches.schedule.period_ends_before_it_starts";
    public const string PeriodWithNoEndCode = "branches.schedule.period_needs_an_end";
    public const string UnknownZoneCode = "branches.schedule.time_zone_unknown";

    public static readonly Error NotWholeMinutes = Error.Validation(
        NotWholeMinutesCode,
        "An hour has minutes, and no seconds."
    );

    public static readonly Error NoLength = Error.Validation(
        NoLengthCode,
        "A shift does not end at the hour it starts. What is open all day is said as such."
    );

    public static readonly Error NoShifts = Error.Validation(
        NoShiftsCode,
        "A day has at least one shift. What is closed is said as such."
    );

    public static readonly Error TooManyShifts = Error.Validation(
        TooManyShiftsCode,
        $"A day has up to {DayHours.MaxShifts} shifts."
    );

    public static readonly Error DaysMissing = Error.Validation(
        DaysMissingCode,
        "A week says its seven days, also the ones it is closed."
    );

    public static readonly Error LastOrder = Error.Validation(
        LastOrderCode,
        $"The last order is taken from 0 to {Timetables.LastOrder.MaxMinutes} minutes before closing."
    );

    public static readonly Error PeriodOrder = Error.Validation(
        PeriodOrderCode,
        "A period does not end before it starts."
    );

    public static readonly Error PeriodWithNoEnd = Error.Validation(
        PeriodWithNoEndCode,
        "Only a closure may have no last day: a period with hours of its own says when it ends."
    );

    public static readonly Error UnknownZone = Error.Validation(
        UnknownZoneCode,
        "A time zone is said by its IANA name, such as America/Argentina/Buenos_Aires."
    );

    public static Error Overlap(Shift before, Shift after) =>
        Error.Validation(OverlapCode, $"The shifts {before} and {after} of the same day overlap.");

    /// <summary>It says how to write what was meant: most of the time, the small hours of the night before.</summary>
    public static Error PastDayEnd(LoadedShift loaded, TimeOnly dayEnd)
    {
        var (end, to) = (Text(dayEnd), Text(loaded.Shift.To));
        var how =
            loaded.Shift.From < dayEnd
                ? $"what is open before then is still of the day before. Write it there, at the end of a shift: 20:00-{to}."
                : "and this shift passes it. End it there, or change when the day ends.";
        return Error.Validation(PastDayEndCode, $"{loaded}: the day of work ends at {end}, {how}");
    }

    /// <summary>The hour the day ends would cut what is loaded. It names each one, so somebody changes them first.</summary>
    public static Error DayEndCrosses(TimeOnly dayEnd, IEnumerable<LoadedShift> cut) =>
        Error.BusinessRule(
            DayEndCrossesCode,
            $"With a day of work that ends at {Text(dayEnd)}, these would be cut: {string.Join("; ", cut)}."
        );

    public static Error ServicesMissing(IEnumerable<Service> services) =>
        Error.Validation(
            ServicesMissingCode,
            $"These have hours of their own, so they have to be said for these days too: {string.Join(", ", services)}."
        );

    private static string Text(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);
}
