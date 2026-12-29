using System.Globalization;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

internal static class TimetableErrors
{
    public const string NotWholeMinutesCode = "branches.schedule.not_whole_minutes";
    public const string HourInvalidCode = "branches.schedule.hour_invalid";
    public const string DayInvalidCode = "branches.schedule.day_invalid";
    public const string ShiftsNotSaidCode = "branches.schedule.shifts_not_expected";
    public const string NoLengthCode = "branches.schedule.shift_has_no_length";
    public const string NoShiftsCode = "branches.schedule.no_shifts";
    public const string TooManyShiftsCode = "branches.schedule.too_many_shifts";
    public const string OverlapCode = "branches.schedule.shifts_overlap";
    public const string DaysMissingCode = "branches.schedule.days_missing";
    public const string LastOrderCode = "branches.schedule.last_order_invalid";
    public const string PastDayEndCode = "branches.schedule.past_day_end";
    public const string DayEndCrossesCode = "branches.schedule.day_end_crosses";
    public const string DayEndTooLateCode = "branches.schedule.day_end_too_late";
    public const string ServicesMissingCode = "branches.schedule.services_missing";
    public const string PeriodOrderCode = "branches.schedule.period_ends_before_it_starts";
    public const string PeriodWithNoEndCode = "branches.schedule.period_needs_an_end";
    public const string OnlyStopsCode = "branches.schedule.only_stops";
    public const string UnknownZoneCode = "branches.schedule.time_zone_unknown";

    public static readonly Error NotWholeMinutes = Error.Validation(
        NotWholeMinutesCode,
        "An hour has minutes, and no seconds."
    );

    public static readonly Error HourInvalid = Error.Validation(
        HourInvalidCode,
        "An hour is written as 09:30, from 00:00 to 23:59."
    );

    public static readonly Error DayInvalid = Error.Validation(
        DayInvalidCode,
        "A day is closed, allDay or shifts, and only one of them."
    );

    public static readonly Error ShiftsNotSaid = Error.Validation(
        ShiftsNotSaidCode,
        "Only a day that opens by shifts has them."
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

    public static readonly Error OnlyStops = Error.BusinessRule(
        OnlyStopsCode,
        "It is open only at its stops, so it has no other hours: a date or a period closes it, and nothing else."
    );

    public static readonly Error UnknownZone = Error.Validation(
        UnknownZoneCode,
        "A time zone is said by its IANA name, such as America/Argentina/Buenos_Aires."
    );

    public static readonly Error DayEndTooLate = Error.Validation(
        DayEndTooLateCode,
        $"A day of work ends at {Text(DayRule.LatestEnd)} of the next one at the latest."
    );

    public static Error Overlap(Shift before, Shift after) =>
        Error.Validation(OverlapCode, $"The shifts {before} and {after} of the same day overlap.");

    /// <summary>It says how to write what was meant: most of the time, the small hours of the night before.</summary>
    public static Error PastDayEnd(LoadedShift loaded, DayLimits limits)
    {
        var shift = loaded.Shift;
        var why = shift switch
        {
            _ when shift.From >= limits.StartsAt =>
                $"it passes the end of the day of work, at {Text(limits.EndsAt)}. End it there, or change when the day ends.",
            _ when shift.IsOverBy(limits.StartsAt) =>
                $"the day of work ends at {Text(limits.StartsAt)}, so all of it is still of the day before. "
                    + $"Write it there, at the end of its last shift{Example(shift, limits)}, or change when the day ends.",
            _ =>
                $"the day of work ends at {Text(limits.StartsAt)}, in the middle of it. Change when the day ends, or start then.",
        };
        return Error.Validation(PastDayEndCode, $"{loaded}: {why}");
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

    /// <summary>A night that starts at eight, for whoever has a day of work that such a night fits in.</summary>
    private static string Example(Shift shift, DayLimits limits)
    {
        var evening = new TimeOnly(20, 0);
        return evening >= limits.StartsAt ? $", such as {Text(evening)}-{Text(shift.To)}" : string.Empty;
    }

    private static string Text(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);
}
