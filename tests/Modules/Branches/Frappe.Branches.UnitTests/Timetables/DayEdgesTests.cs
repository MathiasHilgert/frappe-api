using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>Edges of the day of work, the stops and what comes back, each one found by whoever tried it.</summary>
public sealed class DayEdgesTests
{
    private static readonly DateTimeOffset Noon = At("2027-02-10 12:00");

    /// <summary>
    /// The truck was made to stay at the first stop: it is there until that ends, however near the second one is.
    /// </summary>
    [Test]
    [Arguments("15:30", 0)]
    [Arguments("16:10", 0)]
    [Arguments("16:29", 0)]
    [Arguments("17:00", 1)]
    public async Task OpeningThatMakesAStopLonger_IsAtThatStop(string at, int expected)
    {
        var stops = new[] { Once("2027-02-10", "12:00-15:00"), Once("2027-02-10", "17:00-19:00") };
        var truck = FoodTruck with { Stops = stops, Live = [Opened("2027-02-10 14:50", "2027-02-10 16:30")] };

        await Assert.That(truck.StopAt(At($"2027-02-10 {at}"))?.Id).IsEqualTo(stops[expected].Id);
    }

    /// <summary>
    /// One that touches both goes from one to the other when the second begins, and one that opens early is at the
    /// next.
    /// </summary>
    [Test]
    [Arguments("14:50", "17:30", "16:50", 0)]
    [Arguments("14:50", "17:30", "17:00", 1)]
    [Arguments("14:50", "17:30", "17:10", 1)]
    [Arguments("11:00", "17:30", "11:10", 0)]
    [Arguments("15:20", "17:30", "15:30", 1)]
    [Arguments("11:00", "12:30", "11:10", 0)]
    public async Task OpeningBetweenTwoStops_IsAtTheOneItTouches(string from, string until, string at, int expected)
    {
        var stops = new[] { Once("2027-02-10", "12:00-15:00"), Once("2027-02-10", "17:00-19:00") };
        var truck = FoodTruck with { Stops = stops, Live = [Opened($"2027-02-10 {from}", $"2027-02-10 {until}")] };

        await Assert.That(truck.StopAt(At($"2027-02-10 {at}"))?.Id).IsEqualTo(stops[expected].Id);
    }

    /// <summary>A second opening goes on from the first, which is what touches the stop.</summary>
    [Test]
    public async Task OpeningAfterAnother_IsStillAtTheStopOfTheFirst()
    {
        var stops = new[] { Once("2027-02-10", "12:00-15:00"), Once("2027-02-10", "17:00-19:00") };
        var truck = FoodTruck with
        {
            Stops = stops,
            Live =
            [
                Opened("2027-02-10 14:50", "2027-02-10 15:40"),
                Opened("2027-02-10 15:30", "2027-02-10 16:40", Service.Pickup),
            ],
        };

        await Assert.That(truck.StopAt(At("2027-02-10 16:30"))?.Id).IsEqualTo(stops[0].Id);
    }

    /// <summary>One that ended before has nothing to do with the one of now, which opens the next stop early.</summary>
    [Test]
    public async Task OpeningApartFromAnother_IsAtItsOwnStop()
    {
        var stops = new[] { Once("2027-02-10", "12:00-15:00"), Once("2027-02-10", "17:00-19:00") };
        var truck = FoodTruck with
        {
            Stops = stops,
            Live =
            [
                Opened("2027-02-10 14:50", "2027-02-10 15:40"),
                Opened("2027-02-10 16:20", "2027-02-10 17:10", Service.Pickup),
            ],
        };

        await Assert.That(truck.StopAt(At("2027-02-10 16:30"))?.Id).IsEqualTo(stops[1].Id);
    }

    /// <summary>
    /// At six it is still Monday in a branch whose day ends at eight, and so it is in the one that is like it.
    /// </summary>
    [Test]
    public async Task BranchLikeAnother_BeginsInTheSameDayOfWork()
    {
        var other = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(other.EndDayAt(new(8, 0), WorkingBranch, At("2027-01-04 12:00")));
        Must(other.Plan(HoursOf(Day("20:00-07:00")), WorkingBranch, EveryService, Noon));
        Must(
            other.PlanNext(
                new(HoursOf(Day("10:00-20:00")), Date("2027-02-16")),
                WorkingBranch,
                EveryService,
                At("2027-02-15 12:00")
            )
        );
        var early = At("2027-02-16 06:00");

        var copy = Schedule.Like(other, BranchId.New(), BuenosAires, early);

        await Assert.That(copy.AsTimetable(hasStops: false).DayOf(early)).IsEqualTo(Date("2027-02-15"));
        await Assert.That((copy.Hours, copy.NextHours)).IsEqualTo((other.Hours, other.NextHours));
    }

    /// <summary>It may be loaded again or taken away, so whoever loads the stops has to see it.</summary>
    [Test]
    public async Task StopWithEveryVisitCancelled_IsShown_ToWhoeverLoadsThem()
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var stop = WeeklyFrom(DayOfWeek.Friday, "2027-02-12", "2027-02-12", "12:00-15:00");
        var another = Once("2027-02-13", "12:00-15:00");
        Must(truck.Load(stop, WorkingTruck, Noon));
        Must(truck.Load(another, WorkingTruck, Noon));
        Must(truck.Cancel(stop.Id, Date("2027-02-12"), isCancelled: true, WorkingTruck, Noon));

        await Assert.That(truck.StopsToLoad(Noon).Select(one => one.Id)).IsEquivalentTo([another.Id, stop.Id]);
        await Assert.That(truck.StopsFrom(Date("2027-02-10")).Select(one => one.Id)).IsEquivalentTo([another.Id]);
        await Assert.That(truck.StopsToLoad(At("2027-02-13 12:00")).Select(one => one.Id)).IsEquivalentTo([another.Id]);
    }

    /// <summary>The one of today is one of the hundred, until it is over.</summary>
    [Test]
    public async Task SingleStopOfToday_CountsWithTheOthers()
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        foreach (var index in Enumerable.Range(0, Schedule.MaxSingleStops))
            Must(
                truck.Load(Once($"{Date("2027-02-10").AddDays(index):yyyy-MM-dd}", "13:00-15:00"), WorkingTruck, Noon)
            );

        var refused = truck.Load(Once("2027-08-01", "13:00-15:00"), WorkingTruck, Noon);
        var taken = truck.Load(Once("2027-08-01", "13:00-15:00"), WorkingTruck, At("2027-02-10 15:30"));

        await Assert.That(refused.Error).IsEqualTo(StopErrors.TooMany);
        await Assert.That(taken.IsSuccess).IsTrue();
    }

    /// <summary>What is left for tonight of the one that was moved is no other stop.</summary>
    [Test]
    public async Task SingleStopMovedWhileTheTruckIsThere_IsStillOne()
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var today = Once("2027-02-10", "12:00-15:00");
        var last = Once("2027-06-30", "12:00-15:00");
        Must(truck.Load(today, WorkingTruck, Noon.AddHours(-2)));
        Must(truck.Load(last, WorkingTruck, Noon));
        foreach (var index in Enumerable.Range(1, Schedule.MaxSingleStops - 2))
            Must(
                truck.Load(Once($"{Date("2027-02-10").AddDays(index):yyyy-MM-dd}", "12:00-15:00"), WorkingTruck, Noon)
            );

        var there = At("2027-02-10 13:00");
        Must(truck.Load(Stop.Once(today.Id, Date("2027-07-01"), Shift("12:00-15:00"), Square), WorkingTruck, there));

        Must(truck.Load(Stop.Once(last.Id, Date("2027-06-29"), Shift("12:00-15:00"), Square), WorkingTruck, there));
        await Assert
            .That(truck.Load(Once("2027-08-01", "12:00-15:00"), WorkingTruck, there).Error)
            .IsEqualTo(StopErrors.TooMany);
    }

    /// <summary>Its last Friday passed, though it was said to end on Sunday: nobody can bring anything back.</summary>
    [Test]
    [Arguments("2027-02-12 13:00", false, true)]
    [Arguments("2027-02-12 13:00", true, true)]
    [Arguments("2027-02-13 12:00", false, false)]
    [Arguments("2027-02-13 12:00", true, false)]
    public async Task WeeklyStopWithNoDayLeft_IsShownNoMore(string at, bool isCancelled, bool isShown)
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var stop = WeeklyFrom(DayOfWeek.Friday, "2027-02-05", "2027-02-14", "12:00-15:00");
        Must(truck.Load(stop, WorkingTruck, At("2027-02-04 12:00")));
        if (isCancelled)
            Must(truck.Cancel(stop.Id, Date("2027-02-12"), isCancelled: true, WorkingTruck, Noon));

        await Assert.That(truck.StopsToLoad(At(at)).Count > 0).IsEqualTo(isShown);
    }

    /// <summary>The end of the day changes tomorrow: until then both are in the day that they were in.</summary>
    [Test]
    [Arguments("08:00", "03:00", "2027-02-16 06:00", "2027-02-15")]
    [Arguments("03:00", "08:00", "2027-02-16 02:00", "2027-02-15")]
    [Arguments("03:00", "08:00", "2027-02-16 04:00", "2027-02-16")]
    [Arguments("08:00", "03:00", "2027-02-16 09:00", "2027-02-16")]
    public async Task BranchLikeAnother_ChangesTheEndOfItsDayWithIt(string end, string next, string at, string day)
    {
        var other = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(other.EndDayAt(Time(end), WorkingBranch, At("2027-01-04 12:00")));
        Must(other.EndDayAt(Time(next), WorkingBranch, At("2027-02-15 12:00")));

        var copy = Schedule.Like(other, BranchId.New(), BuenosAires, At(at));

        await Assert.That(other.AsTimetable(hasStops: false).DayOf(At(at))).IsEqualTo(Date(day));
        await Assert.That(copy.AsTimetable(hasStops: false).DayOf(At(at))).IsEqualTo(Date(day));
        await Assert.That(copy.AsTimetable(hasStops: false).LastRule.EndsAt).IsEqualTo(Time(next));
    }

    /// <summary>A period of one day is judged as a date of that day.</summary>
    [Test]
    [Arguments("03:00", "2027-02-10", "20:00-04:00")]
    [Arguments("08:00", "2027-02-11", "06:00-12:00")]
    public async Task PeriodOfOneDay_FitsWhereADateDoes(string end, string day, string shift)
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(schedule.EndDayAt(Time(end), WorkingBranch, Noon));
        var timetable = schedule.AsTimetable(hasStops: false);

        Must(timetable.Accepts(On(day, Day(shift))));
        Must(timetable.Accepts(Period.Create(PeriodId.New(), Date(day), Date(day), HoursOf(Day(shift))).Value));
    }

    /// <summary>On the day that the end changes, the day begins where the one before ended: at five, and not at three.
    /// </summary>
    [Test]
    [Arguments("2027-02-10", "2027-02-10", "04:00-05:00", false)]
    [Arguments("2027-02-11", "2027-02-11", "04:00-05:00", false)]
    [Arguments("2027-02-10", "2027-02-20", "04:00-12:00", false)]
    [Arguments("2027-02-12", "2027-02-20", "04:00-12:00", true)]
    [Arguments("2027-02-11", "2027-02-20", "05:00-12:00", true)]
    public async Task Period_FitsInTheDayThatChangesToo(string first, string last, string shift, bool isTaken)
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(schedule.EndDayAt(new(3, 0), WorkingBranch, Noon));

        var loaded = schedule.Load(
            Period.Create(PeriodId.New(), Date(first), Date(last), HoursOf(Day(shift))).Value,
            Loading.Replaces,
            WorkingBranch,
            Noon
        );

        await Assert.That(loaded.IsSuccess).IsEqualTo(isTaken);
    }

    [Test]
    public async Task Moment_BeginsWithTheDay_WhenItsEndChanges()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(schedule.EndDayAt(new(3, 0), WorkingBranch, Noon));
        var hours = HoursOf(Day("03:00-09:00")) with
        {
            Moments = [Moment.Create(new("breakfast"), Week.Days, Shift("03:30-08:00")).Value],
        };
        Must(schedule.Plan(hours, WorkingBranch, EveryService, Noon));
        var timetable = schedule.AsTimetable(hasStops: false);

        await Assert.That(timetable.MomentsOf(Date("2027-02-11")).Single().From).IsEqualTo(At("2027-02-11 05:00"));
        await Assert.That(timetable.MomentsOf(Date("2027-02-12")).Single().From).IsEqualTo(At("2027-02-12 03:30"));
    }

    /// <summary>
    /// The end of the day changes before the next hours begin, or with them, or after: nobody looked at the week that
    /// comes back.
    /// </summary>
    [Test]
    [Arguments("2027-02-11")]
    [Arguments("2027-02-12")]
    [Arguments("2027-02-20")]
    public async Task Breakfast_DoesNotGoToAnotherDay_WhenTheNextHoursAreTakenAway(string from)
    {
        var schedule = WithBreakfastOnSaturday();
        Must(
            schedule.PlanNext(
                new(HoursOf(Day("12:00-23:00")), Date(from)),
                WorkingBranch,
                EveryService,
                At("2027-02-09 12:00")
            )
        );
        var ends = schedule.EndDayAt(new(11, 0), WorkingBranch, Noon);

        // From the twentieth on, the breakfast of the thirteenth is still to come, so the end of the day is what is
        // refused.
        if (ends.IsFailure)
        {
            await Assert.That(from).IsEqualTo("2027-02-20");
            return;
        }

        var refused = schedule.UnplanNext(isInService: true, EveryService, Noon);

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.DayEndCrossesCode);
    }

    /// <summary>Loaded again for the new end, the same words are of the night, and nobody is told otherwise.</summary>
    [Test]
    public async Task WeekLoadedForTheNewEnd_ComesBack()
    {
        var schedule = WithBreakfastOnSaturday();
        var hours = schedule.Hours!;
        Must(
            schedule.PlanNext(new(HoursOf(Day("12:00-23:00")), Date("2027-02-12")), WorkingBranch, EveryService, Noon)
        );
        Must(schedule.EndDayAt(new(11, 0), WorkingBranch, Noon));
        Must(schedule.Plan(hours, WorkingBranch, EveryService, Noon));

        Must(schedule.UnplanNext(isInService: true, EveryService, Noon));

        await Assert.That(schedule.NextHours).IsNull();
    }

    private static Schedule WithBreakfastOnSaturday()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var hours = HoursOf(DayHours.AllDay) with
        {
            Moments = [Moment.Create(new("breakfast"), [DayOfWeek.Saturday], Shift("06:00-10:00")).Value],
        };
        Must(schedule.Plan(hours, WorkingBranch, EveryService, At("2027-02-09 12:00")));
        return schedule;
    }
}
