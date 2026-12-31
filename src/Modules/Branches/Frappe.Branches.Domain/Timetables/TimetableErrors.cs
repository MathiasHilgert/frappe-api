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
    public const string LoadedWithoutServicesCode = "branches.schedule.loaded_without_services";
    public const string MomentOutsideCode = "branches.schedule.moment_outside";
    public const string MomentRepeatedCode = "branches.schedule.moment_repeated";
    public const string MomentWithNoDaysCode = "branches.schedule.moment_has_no_days";
    public const string MomentsOnlyInAWeekCode = "branches.schedule.moments_not_expected";
    public const string TooManyMomentsCode = "branches.schedule.too_many_moments";
    public const string PeriodOrderCode = "branches.schedule.period_ends_before_it_starts";
    public const string PeriodWithNoEndCode = "branches.schedule.period_needs_an_end";
    public const string OnlyStopsCode = "branches.schedule.only_stops";
    public const string DatePassedCode = "branches.schedule.date_passed";
    public const string DateTooFarCode = "branches.schedule.date_too_far";
    public const string PeriodPassedCode = "branches.schedule.period_passed";
    public const string PeriodOverlapsCode = "branches.schedule.period_overlaps";
    public const string TooManyPeriodsCode = "branches.schedule.too_many_periods";
    public const string AlreadyLoadedCode = "branches.schedule.already_loaded";
    public const string NextHoursNotAheadCode = "branches.schedule.next_hours_not_ahead";
    public const string TooManyDatesCode = "branches.schedule.too_many_dates";
    public const string LiveEndInvalidCode = "branches.live.end_invalid";
    public const string LiveTooLateCode = "branches.live.too_late";
    public const string LiveEndPassedCode = "branches.live.end_passed";
    public const string InstantInvalidCode = "branches.live.instant_invalid";
    public const string LiveNotOfferedCode = "branches.live.not_offered";
    public const string LiveNotFoundCode = "branches.live.not_found";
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

    public static readonly Error MomentRepeated = Error.Validation(
        MomentRepeatedCode,
        "A moment is at one time on each day of the week."
    );

    public static readonly Error MomentWithNoDays = Error.Validation(
        MomentWithNoDaysCode,
        "A moment says at least one day of the week."
    );

    /// <summary>The ones of the week are cut to the hours of a date and of a period.</summary>
    public static readonly Error MomentsOnlyInAWeek = Error.Validation(
        MomentsOnlyInAWeekCode,
        "Only the hours of every week say moments: in a period they are cut to its hours."
    );

    public static readonly Error TooManyMoments = Error.Validation(
        TooManyMomentsCode,
        $"The hours have up to {Hours.MaxMoments} moments."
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

    public static readonly Error DatePassed = Error.BusinessRule(DatePassedCode, "A date that passed stays as it was.");

    public static readonly Error DateTooFar = Error.BusinessRule(
        DateTooFarCode,
        $"A date is loaded up to {Branch.MonthsAhead} months ahead."
    );

    public static readonly Error PeriodPassed = Error.BusinessRule(
        PeriodPassedCode,
        "A period starts today or later, and one that ended stays as it was."
    );

    public static readonly Error PeriodOverlaps = Error.Conflict(
        PeriodOverlapsCode,
        "Another period has some of those days."
    );

    public static readonly Error TooManyPeriods = Error.BusinessRule(
        TooManyPeriodsCode,
        $"A branch has up to {Schedules.Schedule.MaxPeriods} periods ahead."
    );

    /// <summary>For a group of branches, where each one that has something is told and left as it is.</summary>
    public static readonly Error AlreadyLoaded = Error.Conflict(
        AlreadyLoadedCode,
        "The branch already has something on those days."
    );

    public static readonly Error NextHoursNotAhead = Error.BusinessRule(
        NextHoursNotAheadCode,
        "The next hours count from tomorrow on. The ones of today are loaded as the normal week."
    );

    public static readonly Error TooManyDates = Error.BusinessRule(
        TooManyDatesCode,
        $"A branch has up to {Schedules.Schedule.MaxDates} dates ahead."
    );

    public static readonly Error LiveEndInvalid = Error.Validation(
        LiveEndInvalidCode,
        "Say one of these: minutes, from 1 on; until, an instant; or restOfDay."
    );

    public static readonly Error LiveTooLate = Error.BusinessRule(
        LiveTooLateCode,
        "It ends with the day of work at the latest."
    );

    public static readonly Error LiveEndPassed = Error.BusinessRule(LiveEndPassedCode, "It ends after now.");

    public static readonly Error InstantInvalid = Error.Validation(
        InstantInvalidCode,
        "It is not an instant with its offset: write 2026-12-29T17:00:00-03:00."
    );

    public static readonly Error LiveNotOffered = Error.BusinessRule(
        LiveNotOfferedCode,
        "The branch does not serve in that way, so there is nothing to pause nor to open."
    );

    public static readonly Error LiveNotFound = Error.NotFound(
        LiveNotFoundCode,
        "There is no such pause nor extra opening."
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

    /// <summary>
    /// The hour the day ends would cut what is loaded. It names each one, so somebody changes them first.
    /// </summary>
    public static Error DayEndCrosses(TimeOnly dayEnd, IEnumerable<LoadedShift> cut) =>
        Error.BusinessRule(
            DayEndCrossesCode,
            $"With a day of work that ends at {Text(dayEnd)}, these would be cut: {string.Join("; ", cut)}."
        );

    public static Error ServicesMissing(IEnumerable<Service> services) =>
        Error.Validation(
            ServicesMissingCode,
            $"These have hours of their own, so they have to be said for these days too: {string.Join(", ", services.Select(ServiceCode.Of))}."
        );

    /// <summary>
    /// The other way round: the week changes, and what was loaded before it does not say them. It names each one.
    /// </summary>
    public static Error LoadedWithoutServices(IEnumerable<(string Days, List<Service> Missing)> loaded)
    {
        var each = loaded.Select(one => $"{one.Days} ({string.Join(", ", one.Missing.Select(ServiceCode.Of))})");
        return Error.BusinessRule(
            LoadedWithoutServicesCode,
            $"These do not say the hours of what has its own in that week. Say them there first: {string.Join("; ", each)}."
        );
    }

    /// <summary>
    /// In the small hours it says of which night they are, which is what was mistaken most of the time.
    /// </summary>
    public static Error MomentOutside(Moment moment, DayOfWeek day, DayLimits limits)
    {
        var night = moment.IsAfterMidnight(limits)
            ? $" What starts before {Text(limits.EndsAt)} is of the night of the day before: say that day."
            : string.Empty;
        return Error.Validation(
            MomentOutsideCode,
            $"A moment is inside the hours of the branch, and {moment.Code.Value} {moment.Shift} is not on {day}.{night}"
        );
    }

    /// <summary>A night that starts at eight, for whoever has a day of work that such a night fits in.</summary>
    private static string Example(Shift shift, DayLimits limits)
    {
        var evening = new TimeOnly(20, 0);
        return evening >= limits.StartsAt ? $", such as {Text(evening)}-{Text(shift.To)}" : string.Empty;
    }

    private static string Text(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);
}
