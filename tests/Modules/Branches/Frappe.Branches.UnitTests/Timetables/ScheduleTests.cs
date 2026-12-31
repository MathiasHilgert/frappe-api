using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

public sealed class ScheduleTests
{
    [Test]
    public async Task NewSchedule_IsInTheZoneOfItsCity_FromTheDayItIsThere()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, Utc("2027-01-05 02:00"));

        await Assert
            .That(schedule.Rules.Single())
            .IsEqualTo(new DayRule(Date("2027-01-04"), BuenosAires, Time("05:00")));
    }

    /// <summary>Created at two in the morning and moved at once: the night that is not over yet goes on being of its first city.</summary>
    [Test]
    public async Task BranchCreatedAndMovedInTheSameNight_KeepsTheZoneOfThatNight()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-05 02:00"));

        schedule.MoveTo(NewYork, At("2027-01-05 02:10"));

        await Assert
            .That(
                schedule.Rules.SequenceEqual([
                    new(Date("2027-01-04"), BuenosAires, Time("05:00")),
                    new(Date("2027-01-05"), NewYork, Time("05:00")),
                ])
            )
            .IsTrue();
    }

    [Test]
    public async Task BranchThatNeverWorked_ChangesItsZoneWithNothingBehind()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));

        schedule.StartIn(NewYork);

        await Assert.That(schedule.Rules.Single()).IsEqualTo(new DayRule(Date("2027-01-04"), NewYork, Time("05:00")));
        await Assert.That(schedule.Zone).IsEqualTo(NewYork);
    }

    /// <summary>At two in the morning it is still the day before, so the next day of work is today.</summary>
    [Test]
    [Arguments("2027-02-10 12:00", "2027-02-11")]
    [Arguments("2027-02-10 02:00", "2027-02-10")]
    public async Task BranchThatMoves_IsInTheOtherZoneFromTheNextDayOfWork(string now, string from)
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));

        schedule.MoveTo(NewYork, At(now));

        await Assert
            .That(
                schedule.Rules.SequenceEqual([
                    new(Date("2027-01-04"), BuenosAires, Time("05:00")),
                    new(Date(from), NewYork, Time("05:00")),
                ])
            )
            .IsTrue();
    }

    [Test]
    public async Task SecondMoveOfTheSameDay_TakesThePlaceOfTheFirst_AndTheSameZoneIsNoMove()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var cordoba = LocalZone.Create("America/Argentina/Cordoba").Value;

        schedule.MoveTo(BuenosAires, At("2027-02-10 12:00"));
        await Assert.That(schedule.Rules).Count().IsEqualTo(1);

        schedule.MoveTo(NewYork, At("2027-02-10 12:00"));
        schedule.MoveTo(cordoba, At("2027-02-10 13:00"));

        await Assert.That(schedule.Rules).Count().IsEqualTo(2);
        await Assert.That(schedule.Rules[^1]).IsEqualTo(new DayRule(Date("2027-02-11"), cordoba, Time("05:00")));
    }
}
