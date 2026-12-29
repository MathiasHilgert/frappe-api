using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Openings;

/// <summary>
/// Days with an hour less or more. In New York the clocks of 2027 go from 02:00 to 03:00 on 14 March (07:00 UTC), and from
/// 02:00 to 01:00 on 7 November (06:00 UTC); both are Sundays.
/// </summary>
public sealed class OpeningClockTests
{
    [Test]
    public async Task HourThatIsSkipped_IsTheFirstOneThatExists()
    {
        await Assert.That(NewYork.InstantOf(Date("2027-03-14"), 2 * 60)).IsEqualTo(Utc("2027-03-14 07:00"));
        await Assert.That(NewYork.InstantOf(Date("2027-03-14"), (2 * 60) + 30)).IsEqualTo(Utc("2027-03-14 07:00"));
        await Assert.That(NewYork.InstantOf(Date("2027-03-14"), 3 * 60)).IsEqualTo(Utc("2027-03-14 07:00"));
        await Assert.That(NewYork.InstantOf(Date("2027-03-13"), 25 * 60)).IsEqualTo(Utc("2027-03-14 06:00"));
    }

    [Test]
    public async Task HourThatHappensTwice_IsTheFirstOfTheTwo()
    {
        await Assert.That(NewYork.InstantOf(Date("2027-11-07"), 90)).IsEqualTo(Utc("2027-11-07 05:30"));
        await Assert.That(NewYork.InstantOf(Date("2027-11-07"), 2 * 60)).IsEqualTo(Utc("2027-11-07 07:00"));
    }

    [Test]
    public async Task ShiftThatEndsInTheHourThatIsSkipped_EndsWhenTheClocksChange()
    {
        var timetable = Of(HoursOf(Day("20:00-02:30"), lastOrder: 0), NewYork);

        await Assert.That(timetable.Ask(Utc("2027-03-14 04:00")).Branch.OpenUntil).IsEqualTo(Utc("2027-03-14 07:00"));
    }

    [Test]
    public async Task ShiftThatEndsInTheHourThatHappensTwice_EndsTheFirstTime()
    {
        var timetable = Of(HoursOf(Day("20:00-01:30"), lastOrder: 0), NewYork);

        await Assert.That(timetable.Ask(Utc("2027-11-07 04:00")).Branch.OpenUntil).IsEqualTo(Utc("2027-11-07 05:30"));
        await Assert.That(timetable.Ask(Utc("2027-11-07 05:30")).Branch.IsOpen).IsFalse();
        await Assert.That(timetable.Ask(Utc("2027-11-07 06:15")).Branch.IsOpen).IsFalse();
    }

    [Test]
    public async Task DayOfWorkThatEndsInTheHourThatIsSkipped_EndsWhenTheClocksChange()
    {
        var timetable = Of(HoursOf(DayHours.AllDay), NewYork, dayEnd: "02:30");

        await Assert.That(timetable.DayOf(Utc("2027-03-14 06:59"))).IsEqualTo(Date("2027-03-13"));
        await Assert.That(timetable.DayOf(Utc("2027-03-14 07:00"))).IsEqualTo(Date("2027-03-14"));
    }

    [Test]
    public async Task DayOfWorkThatEndsInTheHourThatHappensTwice_EndsTheFirstTime()
    {
        var timetable = Of(HoursOf(DayHours.AllDay), NewYork, dayEnd: "01:30");

        await Assert.That(timetable.DayOf(Utc("2027-11-07 05:29"))).IsEqualTo(Date("2027-11-06"));
        await Assert.That(timetable.DayOf(Utc("2027-11-07 05:30"))).IsEqualTo(Date("2027-11-07"));
        await Assert.That(timetable.DayOf(Utc("2027-11-07 06:15"))).IsEqualTo(Date("2027-11-07"));
    }

    [Test]
    public async Task ShiftThatIsSkippedWhole_DoesNotOpen_AndTheNextWeekSaysWhen()
    {
        var timetable = Of(Only(DayOfWeek.Sunday, "02:10-02:50"), NewYork, dayEnd: "01:00");

        await Assert.That(timetable.Ask(Utc("2027-03-14 06:30")).Branch.OpensAt).IsEqualTo(Utc("2027-03-21 06:10"));
    }

    [Test]
    public async Task ChangeOfTheDayEnd_CountsFromItsDay_AndTheDayBeforeKeepsItsOwn()
    {
        var timetable = Palermo with
        {
            Rules = [.. Palermo.Rules, new(Date("2027-01-05"), BuenosAires, Time("08:00"))],
        };

        await Assert.That(timetable.DayOf(At("2027-01-05 04:59"))).IsEqualTo(Date("2027-01-04"));
        await Assert.That(timetable.DayOf(At("2027-01-05 05:00"))).IsEqualTo(Date("2027-01-05"));
        await Assert.That(timetable.DayOf(At("2027-01-06 07:59"))).IsEqualTo(Date("2027-01-05"));
        await Assert.That(timetable.DayOf(At("2027-01-06 08:00"))).IsEqualTo(Date("2027-01-06"));
    }

    [Test]
    public async Task ChangeOfZone_CountsFromItsDay()
    {
        var timetable = Of(HoursOf(Day("12:00-15:00"))) with
        {
            Rules =
            [
                new(DateOnly.MinValue, NewYork, DayRule.UsualEnd),
                new(Date("2027-01-05"), BuenosAires, DayRule.UsualEnd),
            ],
        };

        await Assert.That(timetable.Ask(Utc("2027-01-04 16:00")).Branch.OpensAt).IsEqualTo(Utc("2027-01-04 17:00"));
        await Assert.That(timetable.Ask(Utc("2027-01-04 21:00")).Branch.OpensAt).IsEqualTo(Utc("2027-01-05 15:00"));
        await Assert.That(timetable.ZoneOf(Date("2027-01-04"))).IsEqualTo(NewYork);
        await Assert.That(timetable.ZoneOf(Date("2027-01-05"))).IsEqualTo(BuenosAires);
    }

    [Test]
    public async Task ShiftThatWasLoadedForTheNextRule_IsCutTonight()
    {
        // It fits in the day that ends at 08:00 from tomorrow on; the one of today still ends at 05:00.
        var timetable = Of(HoursOf(Day("22:00-07:00"), lastOrder: 0)) with
        {
            Rules =
            [
                new(DateOnly.MinValue, BuenosAires, DayRule.UsualEnd),
                new(Date("2027-01-05"), BuenosAires, Time("08:00")),
            ],
        };

        await Assert.That(timetable.Ask("2027-01-04 23:00").Branch.OpenUntil).IsEqualTo(At("2027-01-05 05:00"));
        await Assert.That(timetable.Ask("2027-01-05 23:00").Branch.OpenUntil).IsEqualTo(At("2027-01-06 07:00"));
    }

    [Test]
    public async Task DayBeforeEveryRule_FollowsTheFirstOne()
    {
        var timetable = Palermo with
        {
            Rules =
            [
                new(Date("2027-01-05"), BuenosAires, Time("08:00")),
                new(Date("2027-01-02"), BuenosAires, Time("03:00")),
            ],
        };

        await Assert.That(timetable.DayOf(At("2026-12-30 02:59"))).IsEqualTo(Date("2026-12-29"));
        await Assert.That(timetable.DayOf(At("2026-12-30 03:00"))).IsEqualTo(Date("2026-12-30"));
    }
}
