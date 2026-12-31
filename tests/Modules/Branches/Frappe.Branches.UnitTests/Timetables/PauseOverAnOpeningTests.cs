using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Schedules.Events;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>
/// Somebody opened outside the hours and then has to stop for a while: what they opened goes on when the pause ends. 10
/// February 2027 is a Wednesday, and Palermo is closed from one to seven in the afternoon.
/// </summary>
public sealed class PauseOverAnOpeningTests
{
    private static readonly DateTimeOffset Two = At("2027-02-10 14:00");
    private static readonly DateTimeOffset Three = At("2027-02-10 15:00");

    [Test]
    [Arguments(false, false)]
    [Arguments(true, false)]
    [Arguments(true, true)]
    public async Task Opening_GoesOn_WhenThePauseOverItEnds(bool isDeliveryOpened, bool isDeliveryPaused)
    {
        Service? opened = isDeliveryOpened ? Service.Delivery : null;
        Service? paused = isDeliveryPaused ? Service.Delivery : null;
        var schedule = Working();
        Must(schedule.Change(Opened("2027-02-10 14:00", "2027-02-10 18:00", opened), hasStops: false, Two));

        Must(schedule.Change(Paused("2027-02-10 15:00", "2027-02-10 15:30", paused), hasStops: false, Three));

        await Assert.That(IsOpen(schedule, "2027-02-10 14:30", opened)).IsTrue();
        await Assert.That(IsOpen(schedule, "2027-02-10 15:10", opened)).IsFalse();
        await Assert.That(IsOpen(schedule, "2027-02-10 15:30", opened)).IsTrue();
        await Assert.That(IsOpen(schedule, "2027-02-10 18:00", opened)).IsFalse();
        await Assert.That(schedule.Events().OfType<ScheduleLiveChanged>().Last().Schedule.InForce).Count().IsEqualTo(2);
    }

    /// <summary>
    /// Ending the pause before its time brings it back too, and ending the opening meanwhile does not.
    /// </summary>
    [Test]
    public async Task Opening_GoesOn_OnlyWhileNobodyEndsIt()
    {
        var schedule = Working();
        var (opening, pause) = (
            Opened("2027-02-10 14:00", "2027-02-10 18:00"),
            Paused("2027-02-10 15:00", "2027-02-10 16:00")
        );
        Must(schedule.Change(opening, hasStops: false, Two));
        Must(schedule.Change(pause, hasStops: false, Three));

        Must(schedule.End(pause.Id, isOpen: false, WorkingBranch, At("2027-02-10 15:10")));
        var after = IsOpen(schedule, "2027-02-10 15:20");
        Must(schedule.End(opening.Id, isOpen: true, WorkingBranch, At("2027-02-10 15:30")));

        await Assert.That(after).IsTrue();
        await Assert.That(IsOpen(schedule, "2027-02-10 15:30")).IsFalse();
    }

    /// <summary>
    /// Whoever opens again says until when: neither the pause nor the first opening comes back after.
    /// </summary>
    [Test]
    public async Task OpeningAgain_EndsThePause_AndTheOpeningBefore()
    {
        var schedule = Working();
        Must(schedule.Change(Opened("2027-02-10 14:00", "2027-02-10 18:00"), hasStops: false, Two));
        Must(schedule.Change(Paused("2027-02-10 15:00", "2027-02-10 17:30"), hasStops: false, Three));

        var again = At("2027-02-10 15:30");
        Must(schedule.Change(Opened("2027-02-10 15:30", "2027-02-10 16:00"), hasStops: false, again));

        await Assert.That(IsOpen(schedule, "2027-02-10 15:45")).IsTrue();
        await Assert.That(IsOpen(schedule, "2027-02-10 16:10")).IsFalse();
        await Assert.That(schedule.Live.Count(change => change.IsInForceAt(again))).IsEqualTo(1);
    }

    private static bool IsOpen(Schedule schedule, string at, Service? service = null)
    {
        var said = schedule.AsTimetable(hasStops: false).Ask(at);
        return (service is { } one ? said.Services[one] : said.Branch).IsOpen;
    }

    private static Schedule Working()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, Now);
        Must(schedule.Plan(TimetableBuilder.Palermo.Hours!, WorkingBranch, [Service.EatIn], Now));
        return schedule;
    }
}
