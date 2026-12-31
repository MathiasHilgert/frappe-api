using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Schedules.Events;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>
/// A food truck is at its weekly stop, from five to half past eleven, and somebody moves that stop to another day: it does not close in the
/// middle of the night. 16 February 2027 is a Tuesday.
/// </summary>
public sealed class StopChangedWhileThereTests
{
    private static readonly DateTimeOffset Evening = At("2027-02-16 20:52");
    private static readonly DateOnly Today = Date("2027-02-16");

    /// <summary>Its delivery was open only since the whole truck was: it ends with that.</summary>
    [Test]
    public async Task ExtraOpening_ThatLeanedOnAnother_EndsWithTheStopOfThatOne()
    {
        var truck = TruckWith(Every(DayOfWeek.Tuesday, "2027-02-09"));
        var (all, delivery) = (
            Opened("2027-02-16 16:00", "2027-02-16 17:00"),
            Opened("2027-02-16 16:10", "2027-02-16 16:50", Service.Delivery)
        );
        Must(truck.Change(all, hasStops: true, At("2027-02-16 16:00")));
        Must(truck.Change(delivery, hasStops: true, At("2027-02-16 16:10")));

        var soon = At("2027-02-16 16:20");
        Must(truck.Unload(truck.Stops.Single().Id, isInService: true, soon));

        await Assert.That(truck.Live.Single(change => change.Id == delivery.Id).End).IsEqualTo(soon);
    }

    /// <summary>What pauses it says nothing of where the truck is.</summary>
    [Test]
    public async Task ExtraOpening_ThatIsPaused_IsStillAtItsStop()
    {
        var (stop, noon) = (Every(DayOfWeek.Tuesday, "2027-02-09"), Tuesdays("2027-02-09", "12:00-14:00"));
        var truck = TruckWith(stop);
        Must(truck.Load(noon, hasStops: true, isInService: true, At("2027-02-09 08:00")));
        Must(truck.Change(Opened("2027-02-16 16:30", "2027-02-16 18:00"), hasStops: true, At("2027-02-16 16:30")));
        Must(truck.Change(Paused("2027-02-16 16:35", "2027-02-16 16:50"), hasStops: true, At("2027-02-16 16:35")));

        Must(truck.Unload(noon.Id, isInService: true, At("2027-02-16 16:40")));

        await Assert.That(IsOpen(truck, "2027-02-16 16:45")).IsFalse();
        await Assert.That(IsOpen(truck, "2027-02-16 16:55")).IsTrue();
    }

    [Test]
    public async Task StopThatIsMovedToAnotherWeekday_StaysForTonight()
    {
        var stop = Every(DayOfWeek.Tuesday, "2027-02-09");
        var truck = TruckWith(stop);

        Must(Load(truck, Every(DayOfWeek.Friday, "2027-02-09", stop.Id)));

        await Assert.That(IsOpen(truck, "2027-02-16 20:53")).IsTrue();
        await Assert.That(IsOpen(truck, "2027-02-16 23:30")).IsFalse();
        await Assert.That(IsOpen(truck, "2027-02-19 20:00")).IsTrue();
        await Assert.That(IsOpen(truck, "2027-02-23 20:00")).IsFalse();
        await Assert.That(truck.Stops.Single(one => one.IsOn(Today)).PartOf).IsEqualTo(stop.Id);
    }

    /// <summary>Before it gets there nobody is waiting: today is another day already.</summary>
    [Test]
    public async Task StopThatIsMovedBeforeItsHour_DoesNotGoToday()
    {
        var stop = Every(DayOfWeek.Tuesday, "2027-02-09");
        var truck = TruckWith(stop);

        Must(
            truck.Load(
                Every(DayOfWeek.Friday, "2027-02-09", stop.Id),
                hasStops: true,
                isInService: true,
                At("2027-02-16 12:00")
            )
        );

        await Assert.That(IsOpen(truck, "2027-02-16 20:00")).IsFalse();
        await Assert.That(IsOpen(truck, "2027-02-19 20:00")).IsTrue();
    }

    [Test]
    public async Task StopThatIsMovedAndHidden_IsHiddenTonightToo()
    {
        var stop = Every(DayOfWeek.Tuesday, "2027-02-09");
        var truck = TruckWith(stop);

        Must(Load(truck, Every(DayOfWeek.Friday, "2027-02-09", stop.Id, Square with { IsPublic = false })));

        await Assert.That(truck.Stops.Any(one => one.IsOn(Today))).IsTrue();
        await Assert.That(truck.Stops.Any(one => one.IsPublic)).IsFalse();
    }

    /// <summary>It is open nowhere, so nobody is told that it is.</summary>
    [Test]
    [Arguments("the stop is deleted")]
    [Arguments("today is cancelled")]
    [Arguments("the day is closed")]
    [Arguments("a period closes it")]
    public async Task ExtraOpening_ThatIsLeftWithNoStop_Ends(string what)
    {
        var stop = Every(DayOfWeek.Tuesday, "2027-02-09");
        var truck = TruckWith(stop);
        var before = At("2027-02-16 16:30");
        Must(truck.Change(Opened("2027-02-16 16:30", "2027-02-16 18:00"), hasStops: true, before));

        var soon = At("2027-02-16 16:40");
        Must(
            what switch
            {
                "the stop is deleted" => truck.Unload(stop.Id, isInService: true, soon),
                "today is cancelled" => truck.Cancel(stop.Id, Today, isCancelled: true, isInService: true, soon),
                "the day is closed" => truck.Load(
                    ClosedOn("2027-02-16"),
                    Loading.Replaces,
                    hasStops: true,
                    isInService: true,
                    soon
                ),
                _ => truck.Load(
                    ClosedFrom("2027-02-16", "2027-02-17"),
                    Loading.Replaces,
                    hasStops: true,
                    isInService: true,
                    soon
                ),
            }
        );

        await Assert.That(truck.Live.Single().End).IsEqualTo(soon);
        await Assert.That(truck.Events().OfType<ScheduleChanged>().Last().Schedule.InForce).IsEmpty();
    }

    /// <summary>What still makes a stop longer goes on, and so does a pause, which needs none.</summary>
    [Test]
    public async Task ExtraOpening_OfAnotherStop_GoesOn()
    {
        var (stop, noon) = (Every(DayOfWeek.Tuesday, "2027-02-09"), Tuesdays("2027-02-09", "12:00-14:00"));
        var truck = TruckWith(stop);
        Must(truck.Load(noon, hasStops: true, isInService: true, At("2027-02-09 08:00")));
        var before = At("2027-02-16 16:30");
        Must(truck.Change(Opened("2027-02-16 16:30", "2027-02-16 18:00"), hasStops: true, before));
        Must(truck.Change(Paused("2027-02-16 16:30", "2027-02-16 17:00", Service.Pickup), hasStops: true, before));

        Must(truck.Unload(noon.Id, isInService: true, At("2027-02-16 16:40")));

        await Assert.That(truck.Live.Any(change => change.EndedAt is not null)).IsFalse();
    }

    private static bool IsOpen(Schedule truck, string at) => truck.AsTimetable(hasStops: true).Ask(at).Branch.IsOpen;

    private static Stop Tuesdays(string first, string shift) => WeeklyFrom(DayOfWeek.Tuesday, first, null, shift);

    private static Stop Every(DayOfWeek day, string first, StopId? id = null, StopSpot? spot = null) =>
        Stop.Weekly(id ?? StopId.New(), day, Date(first), lastDay: null, Shift("17:00-23:30"), spot ?? Square).Value;

    private static Result Load(Schedule truck, Stop stop) =>
        truck.Load(stop, hasStops: true, isInService: true, Evening);

    private static Schedule TruckWith(Stop stop)
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(truck.Load(stop, hasStops: true, isInService: true, At("2027-02-09 08:00")));
        return truck;
    }
}
