using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

internal static class StopErrors
{
    public const string PlaceMissingCode = "branches.stop.place_missing";
    public const string NotFoundCode = "branches.stop.not_found";
    public const string NotAFoodTruckCode = "branches.stop.not_a_food_truck";
    public const string OverlapsCode = "branches.stop.overlaps";
    public const string PassedCode = "branches.stop.passed";
    public const string NeverCode = "branches.stop.never";
    public const string WhenCode = "branches.stop.when_invalid";
    public const string TooManyCode = "branches.stop.too_many";
    public const string NotOnThatDayCode = "branches.stop.not_on_that_day";
    public const string NeedsAPlaceCode = "branches.stop.needs_a_place";
    public const string OtherClockCode = "branches.stop.other_clock";
    public const string ShownApartCode = "branches.stop.shown_apart";

    public static readonly Error PlaceMissing = Error.Validation(PlaceMissingCode, "A stop has a place.");

    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "There is no such stop.");

    /// <summary>The rest have an address and hours.</summary>
    public static readonly Error NotAFoodTruck = Error.BusinessRule(NotAFoodTruckCode, "Only a food truck has stops.");

    public static readonly Error Overlaps = Error.Conflict(
        OverlapsCode,
        "Another stop is at the same time of some day: it would be in two places at once."
    );

    public static readonly Error Passed = Error.BusinessRule(
        PassedCode,
        "A stop starts today or later. One that began keeps its first day, and one that ended stays as it was."
    );

    public static readonly Error Never = Error.Validation(
        NeverCode,
        "Between those two dates there is no such day of the week."
    );

    public static readonly Error When = Error.Validation(
        WhenCode,
        "Say one of these: date, for one that goes once; or repeats, for one of every week."
    );

    public static readonly Error TooMany = Error.BusinessRule(
        TooManyCode,
        $"A food truck has up to {Schedules.Schedule.MaxWeeklyStops} weekly stops and {Schedules.Schedule.MaxSingleStops} single ones ahead."
    );

    public static readonly Error NotOnThatDay = Error.BusinessRule(
        NotOnThatDayCode,
        "Only a day to come of a weekly stop is cancelled. A single stop is deleted."
    );

    /// <summary>A food truck is never open without a place.</summary>
    public static readonly Error NeedsAPlace = Error.BusinessRule(
        NeedsAPlaceCode,
        "An extra opening of a food truck makes a stop of that day longer, and this one touches none."
    );

    /// <summary>It may be somebody's home, so whoever shows it proves again who they are.</summary>
    public static readonly Error ShownApart = Error.BusinessRule(
        ShownApartCode,
        "The place of this stop is hidden. Show it on its own, with its publication."
    );

    /// <summary>All of its hours are of one clock, the one of its own city.</summary>
    public static readonly Error OtherClock = Error.BusinessRule(
        OtherClockCode,
        "In that city it is another hour than in the one of the food truck."
    );
}
