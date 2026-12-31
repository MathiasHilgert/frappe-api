using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Schedules.Events;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>The place of a stop may be somebody's home: hiding it is never refused, and showing it again is an act of its own.</summary>
public sealed class HiddenStopTests
{
    private static readonly DateTimeOffset Now = At("2027-02-16 20:52");

    /// <summary>All of it goes: where it goes next, where it is tonight and where it was.</summary>
    [Test]
    public async Task Place_IsHidden_WhereverItIsWritten()
    {
        var (truck, stop) = TruckWithTuesdays();
        Must(truck.Load(Tuesdays(stop.Id, "2027-02-09", "10:00-12:00", isPublic: true), true, true, Now));

        Must(truck.HideStop(stop.Id, isHeardOf: true, Now));
        var told = truck.Events().OfType<ScheduleChanged>().Count();
        Must(truck.HideStop(stop.Id, isHeardOf: true, Now));

        await Assert.That(truck.Stops.Count).IsEqualTo(2);
        await Assert.That(truck.Stops.Any(one => one.IsPublic)).IsFalse();
        await Assert.That(truck.Events().OfType<ScheduleChanged>().Count()).IsEqualTo(told);
        await Assert.That(truck.HideStop(StopId.New(), isHeardOf: true, Now).Error).IsEqualTo(StopErrors.NotFound);
    }

    /// <summary>It was at one stop, and goes every week from now on, at an hour that passed today: tonight is of the same stop.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task SingleStopMadeWeekly_IsHiddenTonightToo(bool isAtOnce)
    {
        var once = Once("2027-02-16", "17:00-23:30");
        var truck = TruckWith(once);

        Must(truck.Load(Tuesdays(once.Id, "2027-02-16", "10:00-12:00", isPublic: !isAtOnce), true, true, Now));
        Must(truck.HideStop(once.Id, isHeardOf: true, Now));

        await AssertAllAreHiddenAsync(truck);
    }

    /// <summary>The street was corrected first, so what is written of tonight has the old one.</summary>
    [Test]
    public async Task StopWhosePlaceWasCorrected_IsHiddenWithTheOldOneToo()
    {
        var (truck, stop) = TruckWithTuesdays();
        var corrected = Square with { Place = StopPlace.Of("Casa", "Gorriti 4102", point: null) };
        var said = Stop.Weekly(stop.Id, DayOfWeek.Tuesday, stop.FirstDay, null, Shift("10:00-12:00"), corrected).Value;
        Must(truck.Load(said, hasStops: true, isInService: true, Now));

        Must(truck.HideStop(stop.Id, isHeardOf: true, Now));

        await AssertAllAreHiddenAsync(truck);
    }

    /// <summary>Whoever hides what is left for tonight hides where it goes on too: it is one stop.</summary>
    [Test]
    public async Task PieceOfTonight_HidesTheOneThatGoesOn()
    {
        var (truck, stop) = TruckWithTuesdays();
        Must(truck.Load(Tuesdays(stop.Id, "2027-02-09", "10:00-12:00", isPublic: true), true, true, Now));

        Must(truck.HideStop(truck.Stops.Single(one => one.Id != stop.Id).Id, isHeardOf: true, Now));

        await AssertAllAreHiddenAsync(truck);
    }

    /// <summary>What is left for tonight may be said again on its own, and is still of the same stop.</summary>
    [Test]
    public async Task PieceThatIsSaidAgain_IsHiddenWithItsStop()
    {
        var (truck, stop) = TruckWithTuesdays();
        Must(truck.Load(Tuesdays(stop.Id, "2027-02-09", "10:00-12:00", isPublic: true), true, true, Now));
        var tonight = truck.Stops.Single(one => one.Id != stop.Id);
        var elsewhere = Square with { Place = StopPlace.Of("Casa", "Gorriti 4102", point: null) };
        var later = Stop.Weekly(
            tonight.Id,
            DayOfWeek.Tuesday,
            tonight.FirstDay,
            tonight.LastDay,
            Shift("17:00-23:45"),
            elsewhere
        );
        Must(truck.Load(later.Value, hasStops: true, isInService: true, Now));

        Must(truck.HideStop(stop.Id, isHeardOf: true, Now));

        await AssertAllAreHiddenAsync(truck);
    }

    /// <summary>Somebody showed tonight on its own, and hides the stop again, in either way: tonight goes too.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task HiddenStop_WhosePieceWasShown_IsHiddenAgain(bool isOnItsOwn)
    {
        var (truck, stop) = TruckWithTuesdays();
        Must(truck.Load(Tuesdays(stop.Id, "2027-02-09", "10:00-12:00", isPublic: false), true, true, Now));
        var (tonight, going) = (
            truck.Stops.Single(one => one.Id != stop.Id),
            truck.Stops.Single(one => one.Id == stop.Id)
        );
        Must(truck.PublishStop(tonight.Id, isInService: true, Now));

        Must(isOnItsOwn ? truck.HideStop(stop.Id, true, Now) : truck.Load(going, hasStops: true, true, Now));

        await AssertAllAreHiddenAsync(truck);
    }

    /// <summary>It goes nowhere any more, and tonight is still written: whoever has its id hides that.</summary>
    [Test]
    public async Task StopThatWasDeleted_IsHidden_WhereItIsStillWritten()
    {
        var (truck, stop) = TruckWithTuesdays();
        Must(truck.Load(Tuesdays(stop.Id, "2027-02-09", "10:00-12:00", isPublic: true), true, true, Now));
        Must(truck.Unload(stop.Id, isInService: true, Now));

        Must(truck.HideStop(stop.Id, isHeardOf: true, Now));

        await Assert.That(truck.Stops.Single().IsPublic).IsFalse();
    }

    /// <summary>Another stop has nothing to do with it.</summary>
    [Test]
    public async Task AnotherStopOfToday_StaysAsItIs()
    {
        var (truck, stop) = TruckWithTuesdays();
        var other = Once("2027-02-16", "12:00-15:00");
        Must(truck.Load(other, hasStops: true, isInService: true, At("2027-02-16 08:00")));
        var elsewhere = Square with { Place = StopPlace.Of("Casa", "Gorriti 4102", point: null) };
        var moved = Stop.Weekly(stop.Id, DayOfWeek.Tuesday, stop.FirstDay, null, Shift("17:00-23:30"), elsewhere).Value;
        Must(truck.Load(moved, hasStops: true, isInService: true, At("2027-02-16 08:00")));
        Must(truck.HideStop(stop.Id, isHeardOf: true, At("2027-02-16 08:00")));

        await Assert.That(truck.Stops.Single(one => one.Id == other.Id).IsPublic).IsTrue();
    }

    /// <summary>One that ended is hidden too, and is not shown again: it goes nowhere.</summary>
    [Test]
    public async Task StopThatEnded_IsHidden_AndNotShown()
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var stop = Once("2027-02-10", "12:00-15:00");
        Must(truck.Load(stop, hasStops: true, isInService: true, At("2027-02-10 08:00")));

        Must(truck.HideStop(stop.Id, isHeardOf: true, Now));

        await Assert.That(truck.Stops.Single().IsPublic).IsFalse();
        await Assert.That(truck.PublishStop(stop.Id, isInService: true, Now).Error).IsEqualTo(StopErrors.Passed);
    }

    /// <summary>Whoever says a stop again cannot show it by the way: that asks for the password.</summary>
    [Test]
    public async Task HiddenStop_IsShown_OnlyOnItsOwn()
    {
        var (truck, stop) = TruckWithTuesdays();
        Must(truck.HideStop(stop.Id, isHeardOf: true, Now));

        var byTheWay = truck.Load(Tuesdays(stop.Id, "2027-02-09", "17:00-23:00", isPublic: true), true, true, Now);
        Must(truck.PublishStop(stop.Id, isInService: true, Now));
        var told = truck.Events().OfType<ScheduleChanged>().Count();
        Must(truck.PublishStop(stop.Id, isInService: true, Now));

        await Assert.That(byTheWay.Error).IsEqualTo(StopErrors.ShownApart);
        await Assert.That(truck.Stops.Single(one => one.Id == stop.Id).IsPublic).IsTrue();
        await Assert.That(truck.Events().OfType<ScheduleChanged>().Count()).IsEqualTo(told);
        await Assert.That(truck.PublishStop(StopId.New(), isInService: true, Now).Error).IsEqualTo(StopErrors.NotFound);
    }

    private static async Task AssertAllAreHiddenAsync(Schedule truck)
    {
        await Assert.That(truck.Stops.Count).IsGreaterThan(1);
        await Assert.That(truck.Stops.Any(stop => stop.IsPublic)).IsFalse();
    }

    private static (Schedule Truck, Stop Stop) TruckWithTuesdays()
    {
        var stop = Tuesdays(StopId.New(), "2027-02-09", "17:00-23:30", isPublic: true);
        return (TruckWith(stop), stop);
    }

    private static Schedule TruckWith(Stop stop)
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(truck.Load(stop, hasStops: true, isInService: true, At("2027-02-09 08:00")));
        return truck;
    }

    private static Stop Tuesdays(StopId id, string first, string shift, bool isPublic) =>
        Stop.Weekly(
            id,
            DayOfWeek.Tuesday,
            Date(first),
            lastDay: null,
            Shift(shift),
            Square with
            {
                IsPublic = isPublic,
            }
        ).Value;
}
