using System.Text.RegularExpressions;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>
/// What is refused, and only that: what it advises would be taken, and what it names is still to come.
/// </summary>
public sealed partial class TimetableRefusalTests
{
    private static readonly Timetable NoWaysOfTheirOwn = Of(HoursOf(Day("09:00-13:00")));
    private static readonly DayRule EndsAtThreeFromTuesday = new(Date("2027-01-05"), BuenosAires, Time("03:00"));

    [Test]
    [Arguments("00:00-03:00")]
    [Arguments("04:00-09:00")]
    public async Task ShiftThatIsAdvised_IsOneThatWouldBeAccepted(string loaded)
    {
        var refused = NoWaysOfTheirOwn.Accepts(Only(DayOfWeek.Saturday, loaded));
        string[] advised =
        [
            .. AnyShift()
                .Matches(refused.Error.Message)
                .Select(match => match.Value)
                .Except([loaded], StringComparer.Ordinal),
        ];

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.PastDayEndCode);
        await Assert.That(advised.Where(shift => !Shift(shift).FitsIn(EndsAt("05:00")))).IsEmpty();
    }

    /// <summary>A club that opens at half past midnight has no evening before it to be the end of.</summary>
    [Test]
    [Arguments("05:00", "00:30-04:00", "still of the day before", "such as 20:00-04:00, or change when the day ends")]
    [Arguments(
        "21:00",
        "19:00-20:30",
        "still of the day before",
        "at the end of its last shift, or change when the day ends"
    )]
    [Arguments("05:00", "04:00-09:00", "in the middle of it", "Change when the day ends, or start then")]
    [Arguments("05:00", "22:00-05:01", "it passes the end of the day of work, at 05:00", "End it there")]
    public async Task Refusal_SaysWhatIsWrongWithThatShift(string dayEnd, string shift, string why, string how)
    {
        var refused = Of(HoursOf(DayHours.Closed), dayEnd: dayEnd).Accepts(Only(DayOfWeek.Saturday, shift));

        await Assert.That(refused.Error.Message).StartsWith($"Saturday {shift}: ").And.Contains(why).And.Contains(how);
    }

    /// <summary>That day starts at the hour of before and ends at the new one.</summary>
    [Test]
    [Arguments("04:00-12:00", false)]
    [Arguments("05:00-12:00", true)]
    [Arguments("20:00-03:00", true)]
    [Arguments("20:00-04:00", false)]
    public async Task DateOnTheDayTheRuleChanges_HasTheLimitsOfThatDay(string shift, bool isTaken)
    {
        var date = On("2027-01-05", Day(shift));
        var loaded = NoWaysOfTheirOwn with { Dates = Dates(date) };

        await Assert.That(WithDayEndFrom("2027-01-05", "03:00").Accepts(date).IsSuccess).IsEqualTo(isTaken);
        await Assert.That(loaded.Accepts(EndsAtThreeFromTuesday).IsSuccess).IsEqualTo(isTaken);
    }

    [Test]
    public async Task HoursOfAFoodTruck_AreRefused_AndAClosureIsNot()
    {
        var hours = HoursOf(Day("09:00-13:00"));
        var period = Period.Create(PeriodId.New(), Date("2027-01-05"), Date("2027-01-20"), hours).Value;

        await Assert.That(FoodTruck.Accepts(hours).Error).IsEqualTo(TimetableErrors.OnlyStops);
        await Assert.That(FoodTruck.Accepts(period).Error).IsEqualTo(TimetableErrors.OnlyStops);
        await Assert.That(FoodTruck.Accepts(ClosedFrom("2027-01-05", null)).IsSuccess).IsTrue();
    }

    [Test]
    public async Task DateBeforeAnEarlierDayEnd_FollowsTheRuleOfItsOwnDay()
    {
        var timetable = WithDayEndFrom("2027-01-05", "03:00");

        await Assert.That(timetable.Accepts(On("2027-01-05", Day("20:00-04:30"))).IsFailure).IsTrue();
        await Assert.That(timetable.Accepts(On("2027-01-04", Day("20:00-04:30"))).IsSuccess).IsTrue();
    }

    [Test]
    public async Task DateBeforeALaterDayEnd_FollowsTheRuleOfItsOwnDay()
    {
        var timetable = WithDayEndFrom("2027-01-05", "08:00");
        var date = On("2027-01-04", Day("22:00-07:00"));

        // What is accepted today is cut in silence, two hours before what was loaded.
        await Assert
            .That((timetable with { Dates = Dates(date) }).Ask("2027-01-04 23:00").Branch.OpenUntil)
            .IsEqualTo(At("2027-01-05 05:00"));
        await Assert.That(timetable.Accepts(On("2027-01-05", Day("22:00-07:00"))).IsSuccess).IsTrue();
        await Assert.That(timetable.Accepts(date).IsFailure).IsTrue();
    }

    [Test]
    [Arguments("2027-01-04", "2027-01-10")]
    [Arguments("2027-01-01", "2027-01-10")]
    public async Task PeriodThatReachesTheNextHours_SaysTheOnesOfWhoeverGetsItsOwn(string first, string last)
    {
        var timetable = NoWaysOfTheirOwn with
        {
            Next = new(HoursOf(Day("09:00-13:00"), delivery: Day("19:00-23:00")), Date("2027-01-04")),
        };

        await Assert.That(timetable.Accepts(OpenFrom("2027-01-01", "2027-01-03")).IsSuccess).IsTrue();
        var refused = timetable.Accepts(OpenFrom(first, last));
        await Assert.That(refused.IsFailure).IsTrue();
        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.ServicesMissingCode);

        static Period OpenFrom(string first, string last) =>
            Period.Create(PeriodId.New(), Date(first), Date(last), HoursOf(Day("10:00-16:00"))).Value;
    }

    [Test]
    public async Task ShiftsThatWouldBeCut_AreToldApart()
    {
        var late = Only(DayOfWeek.Friday, "20:00-04:00");
        var timetable = Of(late) with
        {
            Next = new(late, Date("2027-03-01")),
            Periods = [Period.Create(PeriodId.New(), Date("2027-01-10"), Date("2027-01-20"), late).Value],
        };

        var refused = timetable.Accepts(EndsAtThreeFromTuesday);
        var named = refused.Error.Message.Split("cut: ")[1].TrimEnd('.').Split("; ");

        await Assert.That(named).Count().IsEqualTo(3);
        await Assert.That(named.Distinct(StringComparer.Ordinal)).Count().IsEqualTo(3);
    }

    [Test]
    [Arguments("2027-01-09", false)]
    [Arguments("2027-01-06", true)]
    public async Task PeriodWithNoSuchDayLeft_IsNotCut(string lastDay, bool accepted)
    {
        var timetable = NoWaysOfTheirOwn with
        {
            Periods =
            [
                Period
                    .Create(PeriodId.New(), Date("2027-01-01"), Date(lastDay), Only(DayOfWeek.Saturday, "20:00-04:00"))
                    .Value,
            ],
        };

        await Assert.That(timetable.Accepts(EndsAtThreeFromTuesday).IsSuccess).IsEqualTo(accepted);
    }

    [Test]
    [Arguments("2027-01-09", false)]
    [Arguments("2027-01-06", true)]
    public async Task WeeklyStopWithNoSuchDayLeft_IsNotCut(string lastDay, bool accepted)
    {
        var stop = WeeklyFrom(DayOfWeek.Saturday, "2027-01-01", lastDay, "20:00-04:00");

        await Assert
            .That((FoodTruck with { Stops = [stop] }).Accepts(EndsAtThreeFromTuesday).IsSuccess)
            .IsEqualTo(accepted);
    }

    /// <summary>
    /// The day it changes starts at the hour of before, for a stop as for a date: the order of two acts changes
    /// nothing.
    /// </summary>
    [Test]
    [Arguments("2027-01-05", true)]
    [Arguments("2027-01-06", false)]
    public async Task StopOfTheDayTheEndChanges_StartsWithTheDay(string day, bool accepted)
    {
        var timetable = FoodTruck with { Stops = [Once(day, "05:30-10:00")] };

        var later = timetable.Accepts(new DayRule(Date("2027-01-05"), BuenosAires, Time("08:00")));

        await Assert.That(later.IsSuccess).IsEqualTo(accepted);
    }

    [Test]
    [Arguments("2027-01-10", false)]
    [Arguments("2027-01-07", true)]
    public async Task WeekThatIsReplacedBeforeThatDay_IsNotCut(string next, bool accepted)
    {
        var timetable = Of(Only(DayOfWeek.Saturday, "20:00-04:00")) with
        {
            Next = new(HoursOf(Day("09:00-13:00")), Date(next)),
        };

        await Assert.That(timetable.Accepts(EndsAtThreeFromTuesday).IsSuccess).IsEqualTo(accepted);
    }

    [Test]
    public async Task DateWithHoursOfAFoodTruck_IsRefused_SinceItOnlyCloses()
    {
        await Assert.That(FoodTruck.Accepts(ClosedOn("2026-12-29")).IsSuccess).IsTrue();

        // A branch that has no week yet is no food truck, and may load one.
        await Assert.That(Of(hours: null).Accepts(On("2026-12-29", Day("12:00-18:00"))).IsSuccess).IsTrue();
        await Assert.That(FoodTruck.Accepts(On("2026-12-29", Day("12:00-18:00"))).IsFailure).IsTrue();
    }

    private static Timetable WithDayEndFrom(string day, string end) =>
        NoWaysOfTheirOwn with
        {
            Rules = [.. NoWaysOfTheirOwn.Rules, new(Date(day), BuenosAires, Time(end))],
        };

    [GeneratedRegex(@"\d\d:\d\d-\d\d:\d\d", RegexOptions.NonBacktracking)]
    private static partial Regex AnyShift();
}
