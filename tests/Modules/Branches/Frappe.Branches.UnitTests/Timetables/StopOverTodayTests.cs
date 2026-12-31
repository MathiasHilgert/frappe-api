using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>
/// A stop from twelve to three, given up at eight in the evening of the same day: the food truck was there, so it stays written. 10
/// February 2027 is a Wednesday.
/// </summary>
public sealed class StopOverTodayTests
{
    private static readonly DateTimeOffset Evening = At("2027-02-10 20:00");
    private static readonly DateOnly Today = Date("2027-02-10");

    [Test]
    [Arguments("2027-02-10", null)]
    [Arguments("2027-02-10", "2027-02-24")]
    [Arguments("2027-01-27", null)]
    [Arguments("2027-01-27", "2027-02-10")]
    public async Task WeeklyStop_KeepsTheVisitOfToday_WhenItsTruckStaysSomewhere(string first, string? last)
    {
        var truck = TruckWith(WeeklyFrom(DayOfWeek.Wednesday, first, last, "12:00-15:00"), first);

        Must(
            truck.StayAt(
                HoursOf(Day("09:00-13:00")),
                BuenosAires,
                hasWorked: true,
                isInService: true,
                EveryService,
                Evening
            )
        );

        await AssertWasThereTodayAsync(truck);
    }

    [Test]
    [Arguments("2027-02-10", null)]
    [Arguments("2027-02-10", "2027-02-24")]
    [Arguments("2027-01-27", null)]
    [Arguments("2027-01-27", "2027-02-10")]
    public async Task WeeklyStop_KeepsTheVisitOfToday_WhenItIsTakenAway(string first, string? last)
    {
        var stop = WeeklyFrom(DayOfWeek.Wednesday, first, last, "12:00-15:00");
        var truck = TruckWith(stop, first);

        var taken = truck.Unload(stop.Id, isInService: true, Evening);

        // One with no day left may be refused, as any that passed. Either way it was there.
        await Assert.That(taken.IsSuccess || taken.Error == StopErrors.Passed).IsTrue();
        await AssertWasThereTodayAsync(truck);
    }

    /// <summary>One with no day left has nothing to take away, as any that passed.</summary>
    [Test]
    public async Task StopThatIsOver_WithNoDayLeft_IsNotTakenAway()
    {
        var once = Once("2027-02-10", "12:00-15:00");
        var truck = TruckWith(once, "2027-02-10");
        var weekly = WeeklyFrom(DayOfWeek.Wednesday, "2027-01-27", "2027-02-10", "12:00-15:00");
        var last = TruckWith(weekly, "2027-01-27");

        await Assert.That(truck.Unload(once.Id, isInService: true, Evening).Error).IsEqualTo(StopErrors.Passed);
        await Assert.That(last.Unload(weekly.Id, isInService: true, Evening).Error).IsEqualTo(StopErrors.Passed);
        await AssertWasThereTodayAsync(truck);
        await AssertWasThereTodayAsync(last);
    }

    /// <summary>It was there at noon, so it is not said in the evening that it goes at nine. The same again changes nothing.</summary>
    [Test]
    public async Task StopThatIsOver_IsNotSaidAgain_InAnotherWay()
    {
        var once = Once("2027-02-10", "12:00-15:00");
        var truck = TruckWith(once, "2027-02-10");
        var later = Stop.Once(once.Id, Today, Shift("21:00-23:00"), Square);
        var tomorrow = Stop.Once(once.Id, Today.AddDays(1), Shift("12:00-15:00"), Square);

        var changed = truck.Load(later, hasStops: true, isInService: true, Evening);
        var moved = truck.Load(tomorrow, hasStops: true, isInService: true, Evening);
        Must(truck.Load(once, hasStops: true, isInService: true, Evening));
        Must(truck.Load(Once("2027-02-10", "21:00-23:00"), hasStops: true, isInService: true, Evening));

        await Assert.That((changed.Error, moved.Error)).IsEqualTo((StopErrors.Passed, StopErrors.Passed));
        await Assert.That(truck.Stops.Single(stop => stop.Id == once.Id)).IsEqualTo(once);
    }

    /// <summary>It was there at noon: nobody can say in the evening that it was not, nor that it was when it did not go.</summary>
    [Test]
    public async Task VisitOfToday_IsNotCancelled_NorBroughtBack_OnceItIsOver()
    {
        var stop = WeeklyFrom(DayOfWeek.Wednesday, "2027-01-27", null, "12:00-15:00");
        var truck = TruckWith(stop, "2027-01-27");
        var never = TruckWith(stop, "2027-01-27");
        Must(never.Cancel(stop.Id, Today, isCancelled: true, isInService: true, At("2027-02-10 08:00")));

        var late = truck.Cancel(stop.Id, Today, isCancelled: true, isInService: true, Evening);
        var back = never.Cancel(stop.Id, Today, isCancelled: false, isInService: true, Evening);
        Must(truck.Cancel(stop.Id, Today.AddDays(7), isCancelled: true, isInService: true, Evening));

        await Assert.That((late.Error, back.Error)).IsEqualTo((StopErrors.Passed, StopErrors.Passed));
        await Assert
            .That((truck.Stops.Single().IsOn(Today), never.Stops.Single().IsOn(Today)))
            .IsEqualTo((true, false));
    }

    private static async Task AssertWasThereTodayAsync(Schedule truck)
    {
        var kept = truck.Stops.SingleOrDefault();
        await Assert.That(kept).IsNotNull();
        await Assert.That(kept!.LastDay!.Value).IsGreaterThanOrEqualTo(kept.FirstDay);
        await Assert.That(kept.IsOn(Today)).IsTrue();
        await Assert.That(truck.StopsAhead(Evening)).IsEmpty();
    }

    /// <summary>One with this stop, loaded the morning of its first day.</summary>
    private static Schedule TruckWith(Stop stop, string first)
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(truck.Load(stop, hasStops: true, isInService: true, At($"{first} 08:00")));
        return truck;
    }
}
