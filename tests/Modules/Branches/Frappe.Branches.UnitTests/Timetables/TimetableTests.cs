using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>What may be loaded, and what is refused with the way to say it.</summary>
public sealed class TimetableTests
{
    [Test]
    public async Task SaturdayFromMidnightToThree_IsRefused_AndSaysToWriteItOnFriday()
    {
        var refused = Palermo.Accepts(Only(DayOfWeek.Saturday, "00:00-03:00"));

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.PastDayEndCode);
        await Assert
            .That(refused.Error.Message)
            .IsEqualTo(
                "Saturday 00:00-03:00: the day of work ends at 05:00, so all of it is still of the day before. Write it "
                    + "there, at the end of its last shift, such as 20:00-03:00, or change when the day ends."
            );
        await Assert.That(Palermo.Accepts(Only(DayOfWeek.Friday, "20:00-03:00")).IsSuccess).IsTrue();
    }

    [Test]
    public async Task ShiftThatPassesTheEndOfTheDay_IsRefused()
    {
        var refused = Palermo.Accepts(Only(DayOfWeek.Friday, "20:00-06:00"));

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.PastDayEndCode);
        await Assert
            .That(refused.Error.Message)
            .Contains("Friday 20:00-06:00")
            .And.Contains("change when the day ends");
    }

    [Test]
    public async Task HoursOfAWayOfServing_FollowTheSameRule()
    {
        var refused = Palermo.Accepts(HoursOf(Day("09:00-13:00"), delivery: Day("20:00-06:00")));

        await Assert.That(refused.Error.Message).StartsWith("Monday 20:00-06:00 (Delivery)");
    }

    [Test]
    public async Task Hours_FollowTheRuleThatIsAboutToCount()
    {
        var timetable = Palermo with
        {
            Rules = [.. Palermo.Rules, new(Date("2027-01-05"), BuenosAires, Time("08:00"))],
        };

        await Assert.That(timetable.Accepts(HoursOf(Day("20:00-07:00"))).IsSuccess).IsTrue();
        await Assert.That(timetable.Accepts(HoursOf(Day("07:00-12:00"))).IsFailure).IsTrue();
    }

    [Test]
    public async Task DateWithHours_SaysTheOnesOfWhoeverHasItsOwn()
    {
        var refused = Palermo.Accepts(On("2026-12-24", Day("10:00-16:00")));

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.ServicesMissingCode);
        await Assert.That(refused.Error.Message).Contains("Delivery");
        await Assert.That(Palermo.Accepts(On("2026-12-24", Day("10:00-16:00"), DayHours.Closed)).IsSuccess).IsTrue();
        await Assert.That(Palermo.Accepts(ClosedOn("2026-12-25")).IsSuccess).IsTrue();
    }

    [Test]
    public async Task DateWithDeliveryAlone_IsNotClosed()
    {
        var date = On("2026-12-24", DayHours.Closed, delivery: Day("10:00-18:00"));

        await Assert.That(date.Plan.IsClosed).IsFalse();
        await Assert
            .That((Palermo with { Dates = Dates(date) }).Ask("2026-12-24 12:00").Services[Service.Delivery].IsOpen)
            .IsTrue();
    }

    [Test]
    public async Task DateThatPassesTheEndOfTheDay_IsRefused_ByItsDate()
    {
        var refused = Palermo.Accepts(On("2026-12-31", Day("20:00-04:00"), delivery: Day("20:00-08:00")));

        await Assert.That(refused.Error.Message).StartsWith("2026-12-31 20:00-08:00 (Delivery)");
    }

    [Test]
    public async Task Period_FollowsTheSameRules()
    {
        await Assert
            .That(Accepts(HoursOf(Day("10:00-16:00"))).Error.Code)
            .IsEqualTo(TimetableErrors.ServicesMissingCode);
        await Assert
            .That(Accepts(HoursOf(Day("20:00-06:00"), delivery: DayHours.Closed)).Error.Code)
            .IsEqualTo(TimetableErrors.PastDayEndCode);
        await Assert.That(Accepts(HoursOf(Day("10:00-16:00"), delivery: DayHours.Closed)).IsSuccess).IsTrue();
        await Assert.That(Accepts(hours: null).IsSuccess).IsTrue();

        static Platform.Primitives.Result Accepts(Hours? hours) =>
            Palermo.Accepts(Period.Create(PeriodId.New(), Date("2027-01-05"), Date("2027-01-20"), hours).Value);
    }

    [Test]
    public async Task WhoHasItsOwnHours_IsAskedToTheOnesOfThatDay()
    {
        var timetable = Palermo with { Next = new(HoursOf(Day("12:00-15:00")), Date("2027-01-04")) };

        await Assert.That(timetable.Accepts(On("2027-01-03", Day("10:00-16:00"))).IsFailure).IsTrue();
        await Assert.That(timetable.Accepts(On("2027-01-04", Day("10:00-16:00"))).IsSuccess).IsTrue();
    }

    [Test]
    public async Task DayEndThatCutsWhatIsLoaded_IsRefused_AndNamesEachOne()
    {
        var timetable = Of(Only(DayOfWeek.Friday, "20:00-04:00")) with
        {
            Next = new(Only(DayOfWeek.Monday, "20:00-04:30"), Date("2027-03-01")),
            Dates = Dates(On("2027-01-04", Day("20:00-04:00")), On("2027-01-05", Day("20:00-04:10"))),
            Periods =
            [
                Period
                    .Create(
                        PeriodId.New(),
                        Date("2026-12-01"),
                        Date("2027-01-04"),
                        Only(DayOfWeek.Sunday, "20:00-04:40")
                    )
                    .Value,
                Period
                    .Create(
                        PeriodId.New(),
                        Date("2027-01-10"),
                        Date("2027-01-20"),
                        Only(DayOfWeek.Sunday, "20:00-04:20")
                    )
                    .Value,
            ],
        };

        var refused = timetable.Accepts(new DayRule(Date("2027-01-05"), BuenosAires, Time("03:00")));

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.DayEndCrossesCode);
        await Assert
            .That(refused.Error.Message)
            .IsEqualTo(
                "With a day of work that ends at 03:00, these would be cut: Friday 20:00-04:00; Monday from "
                    + "2027-03-01 on 20:00-04:30; 2027-01-05 20:00-04:10; Sunday from 2027-01-10 to 2027-01-20 20:00-04:20."
            );
    }

    [Test]
    public async Task DayEnd_IgnoresAWeekThatWillHaveBeenReplaced()
    {
        var timetable = Of(HoursOf(Day("20:00-04:00"))) with
        {
            Next = new(HoursOf(Day("12:00-15:00")), Date("2027-01-05")),
        };

        await Assert
            .That(timetable.Accepts(new DayRule(Date("2027-01-05"), BuenosAires, Time("03:00"))).IsSuccess)
            .IsTrue();
        await Assert
            .That(timetable.Accepts(new DayRule(Date("2027-01-04"), BuenosAires, Time("03:00"))).IsFailure)
            .IsTrue();
    }

    [Test]
    public async Task DayEndThatCutsAStop_NamesIt()
    {
        var timetable = FoodTruck with
        {
            Stops =
            [
                Stop.Once(Date("2027-01-04"), Shift("20:00-04:00")),
                Stop.Once(Date("2027-01-05"), Shift("20:00-04:00")),
                Weekly(DayOfWeek.Tuesday, "21:00-04:00"),
                Weekly(DayOfWeek.Tuesday, "12:00-15:00"),
            ],
        };

        var refused = timetable.Accepts(new DayRule(Date("2027-01-05"), BuenosAires, Time("03:00")));

        await Assert
            .That(refused.Error.Message)
            .EndsWith("cut: stop of 2027-01-05 20:00-04:00; stop of Tuesday 21:00-04:00.");
    }

    [Test]
    public async Task DayEndThatCutsNothing_IsAccepted() =>
        await Assert
            .That(Palermo.Accepts(new DayRule(Date("2027-01-05"), BuenosAires, Time("02:00"))).IsSuccess)
            .IsTrue();

    /// <summary>The small hours of the day a branch changes its zone are still of the night before, and of its clocks.</summary>
    [Test]
    [Arguments("2027-01-05 00:30", "2027-01-05 03:30")]
    [Arguments("2027-01-05 04:59", "2027-01-05 07:59")]
    [Arguments("2027-01-05 09:00", "2027-01-05 14:00")]
    public async Task ClockOfABranch_IsTheOneOfTheDayOfWorkItIs(string clock, string instant)
    {
        var timetable = Palermo with
        {
            Rules =
            [
                new(DateOnly.MinValue, BuenosAires, Time("05:00")),
                new(Date("2027-01-05"), NewYork, Time("05:00")),
            ],
        };

        var asked = timetable.InstantOf(At(clock).DateTime);

        await Assert.That(asked).IsEqualTo(Utc(instant));
    }
}
