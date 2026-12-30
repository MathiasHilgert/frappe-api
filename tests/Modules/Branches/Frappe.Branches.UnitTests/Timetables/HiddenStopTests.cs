using Frappe.Branches.Domain.Branches;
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

        Must(truck.HideStop(stop.Id, isInService: true, Now));
        var told = truck.Events().OfType<ScheduleChanged>().Count();
        Must(truck.HideStop(stop.Id, isInService: true, Now));

        await Assert.That(truck.Stops.Count).IsEqualTo(2);
        await Assert.That(truck.Stops.Any(one => one.IsPublic)).IsFalse();
        await Assert.That(truck.Events().OfType<ScheduleChanged>().Count()).IsEqualTo(told);
        await Assert.That(truck.HideStop(StopId.New(), isInService: true, Now).Error).IsEqualTo(StopErrors.NotFound);
    }

    /// <summary>One that ended is hidden too, and is not shown again: it goes nowhere.</summary>
    [Test]
    public async Task StopThatEnded_IsHidden_AndNotShown()
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var stop = Once("2027-02-10", "12:00-15:00");
        Must(truck.Load(stop, hasStops: true, isInService: true, At("2027-02-10 08:00")));

        Must(truck.HideStop(stop.Id, isInService: true, Now));

        await Assert.That(truck.Stops.Single().IsPublic).IsFalse();
        await Assert.That(truck.PublishStop(stop.Id, isInService: true, Now).Error).IsEqualTo(StopErrors.Passed);
    }

    /// <summary>Whoever says a stop again cannot show it by the way: that asks for the password.</summary>
    [Test]
    public async Task HiddenStop_IsShown_OnlyOnItsOwn()
    {
        var (truck, stop) = TruckWithTuesdays();
        Must(truck.HideStop(stop.Id, isInService: true, Now));

        var byTheWay = truck.Load(Tuesdays(stop.Id, "2027-02-09", "17:00-23:00", isPublic: true), true, true, Now);
        Must(truck.PublishStop(stop.Id, isInService: true, Now));
        var told = truck.Events().OfType<ScheduleChanged>().Count();
        Must(truck.PublishStop(stop.Id, isInService: true, Now));

        await Assert.That(byTheWay.Error).IsEqualTo(StopErrors.ShownApart);
        await Assert.That(truck.Stops.Single(one => one.Id == stop.Id).IsPublic).IsTrue();
        await Assert.That(truck.Events().OfType<ScheduleChanged>().Count()).IsEqualTo(told);
        await Assert.That(truck.PublishStop(StopId.New(), isInService: true, Now).Error).IsEqualTo(StopErrors.NotFound);
    }

    private static (Schedule Truck, Stop Stop) TruckWithTuesdays()
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var stop = Tuesdays(StopId.New(), "2027-02-09", "17:00-23:30", isPublic: true);
        Must(truck.Load(stop, hasStops: true, isInService: true, At("2027-02-09 08:00")));
        return (truck, stop);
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
