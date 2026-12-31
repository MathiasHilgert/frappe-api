using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Openings;

/// <summary>
/// The last order of what opens with the day of work. An opening is what was open without a break, also when it passes
/// from one day of work to the next: one no longer than the margin takes orders until it closes. 29 December 2026 is a
/// Tuesday.
/// </summary>
public sealed class ShortOpeningTests
{
    [Test]
    [Arguments("2026-12-29 05:10")]
    [Arguments("2026-12-29 05:00")]
    public async Task ShortShiftThatStartsWithTheDay_AfterANightClosed_TakesOrdersUntilItCloses(string at)
    {
        var timetable = Of(HoursOf(Day("05:00-05:30"), lastOrder: 60));

        await Assert
            .That(timetable.Ask(at).Branch.Say())
            .IsEqualTo("open until 12-29 05:30, orders until 12-29 05:30 (Week)");
    }

    /// <summary>Half an hour in all, of which each half is of another day of work.</summary>
    [Test]
    [Arguments("2026-12-29 23:50")]
    [Arguments("2026-12-30 00:05")]
    public async Task ShortRunOfTwoDays_TakesOrdersUntilItCloses(string at)
    {
        var hours = HoursOf(Day("00:00-00:15", "23:45-00:00"), lastOrder: 60);
        var timetable = Of(hours, dayEnd: "00:00");

        await Assert.That(timetable.Accepts(hours).IsSuccess).IsTrue();
        await Assert
            .That(timetable.Ask(at).Branch.Say())
            .IsEqualTo("open until 12-30 00:15, orders until 12-30 00:15 (Week)");
    }

    [Test]
    [Arguments("2026-12-29 04:50", "Live")]
    [Arguments("2026-12-29 05:10", "Week")]
    public async Task ShortExtraOpening_ThatGoesOnInTheNextDay_TakesOrdersUntilItCloses(string at, string layer)
    {
        var timetable = Of(HoursOf(Day("05:00-05:15"), lastOrder: 60)) with
        {
            Live = [Opened("2026-12-29 04:45", "2026-12-29 05:00")],
        };

        await Assert
            .That(timetable.Ask(at).Branch.Say())
            .IsEqualTo($"open until 12-29 05:15, orders until 12-29 05:15 ({layer})");
    }

    /// <summary>The same half hour is taken well when it touches no limit of a day.</summary>
    [Test]
    public async Task ShortExtraOpening_ThatEndsWithTheDay_TakesOrdersUntilItCloses()
    {
        var timetable = Of(HoursOf(Day("19:00-23:00"), lastOrder: 60)) with
        {
            Live = [Opened("2026-12-29 04:30", "2026-12-29 05:00")],
        };

        await Assert
            .That(timetable.Ask("2026-12-29 04:40").Branch.Say())
            .IsEqualTo("open until 12-29 05:00, orders until 12-29 05:00 (Live)");
    }

    /// <summary>What is left of a long night in the next day is no opening of its own.</summary>
    [Test]
    public async Task EndOfALongRun_InTheNextDay_TakesNoOrders()
    {
        var timetable = Of(HoursOf(Day("05:00-05:30", "20:00-05:00"), lastOrder: 60));

        await Assert
            .That(timetable.Ask("2026-12-29 05:10").Branch.Say())
            .IsEqualTo("open until 12-29 05:30, no orders since 12-29 04:30 (Week)");
    }

    [Test]
    public async Task ShortShift_AfterADayOpenWhole_TakesNoOrders()
    {
        var timetable = Of(HoursOf(Day("05:00-05:30"), lastOrder: 60)) with
        {
            Dates = Dates(On("2026-12-28", DayHours.AllDay)),
        };

        await Assert
            .That(timetable.Ask("2026-12-29 05:10").Branch.Say())
            .IsEqualTo("open until 12-29 05:30, no orders since 12-29 04:30 (Week)");
    }

    [Test]
    public async Task OnlyDayOpenWhole_HasItsLastOrderBeforeItsEnd()
    {
        var timetable = Of(HoursOf(DayHours.Closed, lastOrder: 60)) with
        {
            Dates = Dates(On("2026-12-28", DayHours.AllDay)),
        };

        await Assert
            .That(timetable.Ask("2026-12-29 04:30").Branch.Say())
            .IsEqualTo("open until 12-29 05:00, no orders since 12-29 04:00 (Date)");
    }

    /// <summary>A shift is of the day it starts, so nobody may load one in the small hours that end a day.</summary>
    [Test]
    public async Task ShiftBeforeTheDayStarts_IsRefused()
    {
        var hours = HoursOf(Day("04:45-05:00"), lastOrder: 60);

        await Assert.That(Of(hours).Accepts(hours).IsFailure).IsTrue();
    }

    /// <summary>
    /// A short shift after an opening of the moment is measured alone, in the middle of a day and at its limit.
    /// </summary>
    [Test]
    [Arguments("12:00-12:20", "2026-12-29 10:00", "2026-12-29 12:00", "2026-12-29 12:10", "12-29 12:20")]
    [Arguments("05:00-05:20", "2026-12-29 03:00", "2026-12-29 05:00", "2026-12-29 05:10", "12-29 05:20")]
    public async Task ShortShift_AfterALongExtraOpening_IsMeasuredAlone(
        string shift,
        string from,
        string until,
        string at,
        string end
    )
    {
        var timetable = Of(HoursOf(Day(shift), lastOrder: 30)) with { Live = [Opened(from, until)] };

        await Assert.That(timetable.Ask(at).Branch.Say()).IsEqualTo($"open until {end}, orders until {end} (Week)");
    }

    /// <summary>
    /// Whoever extends a night for less than the margin wants to sell, also when the day of work ends in between.
    /// </summary>
    [Test]
    [Arguments("10:00-12:00", "2026-12-29 12:00", "2026-12-29 12:20", "2026-12-29 12:10", "12-29 12:20")]
    [Arguments("19:00-05:00", "2026-12-29 05:00", "2026-12-29 05:20", "2026-12-29 05:10", "12-29 05:20")]
    public async Task ShortExtension_TakesOrdersUntilItCloses(
        string shift,
        string from,
        string until,
        string at,
        string end
    )
    {
        var timetable = Of(HoursOf(Day(shift), lastOrder: 30)) with { Live = [Opened(from, until)] };

        await Assert.That(timetable.Ask(at).Branch.Say()).IsEqualTo($"open until {end}, orders until {end} (Live)");
    }
}
