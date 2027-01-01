using System.Globalization;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Schedules.Events;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>What ends or begins today is still of today, in each part of a schedule.</summary>
public sealed class ScheduleEdgesTests
{
    private static readonly DateTimeOffset Noon = At("2027-02-10 12:00");

    [Test]
    public async Task DatesAndPeriods_AreToldInOrder_FromTheOnesOfTodayOn()
    {
        var schedule = Working();
        foreach (var day in new[] { "2027-03-05", "2027-02-10", "2027-03-01" })
            Must(schedule.Load(ClosedOn(day), Loading.Replaces, WorkingBranch, Noon));

        foreach (var (first, last) in new[] { ("2027-04-01", "2027-04-02"), ("2027-02-10", "2027-02-11") })
            Must(schedule.Load(ClosedFrom(first, last), Loading.Replaces, WorkingBranch, Noon));

        var today = schedule.FactsAt(At("2027-02-11 12:00"));
        var tomorrow = schedule.FactsAt(At("2027-02-12 12:00"));

        await Assert.That(Days(schedule.FactsAt(Noon).Dates.Select(date => date.Day))).IsEqualTo("02-10,03-01,03-05");
        await Assert.That(Days(today.Dates.Select(date => date.Day))).IsEqualTo("03-01,03-05");
        await Assert.That(Days(today.Periods.Select(period => period.FirstDay))).IsEqualTo("02-10,04-01");
        await Assert.That(Days(tomorrow.Periods.Select(period => period.FirstDay))).IsEqualTo("04-01");
    }

    [Test]
    public async Task PeriodThatEndsToday_IsTakenAwayToday_AndNotTomorrow()
    {
        var schedule = Working();
        var period = ClosedFrom("2027-02-10", "2027-02-11");
        Must(schedule.Load(period, Loading.Replaces, WorkingBranch, Noon));

        var late = schedule.Unload(period.Id, isInService: true, At("2027-02-12 12:00"));
        Must(schedule.Unload(period.Id, isInService: true, At("2027-02-11 12:00")));

        await Assert.That(late.Error).IsEqualTo(TimetableErrors.PeriodPassed);
        await Assert.That(schedule.Periods.Single().LastDay).IsEqualTo(Date("2027-02-10"));
    }

    /// <summary>It is said again with its first day, which passed, as long as it did not end.</summary>
    [Test]
    public async Task PeriodThatEndsToday_MayStillGoOn()
    {
        var schedule = Working();
        var period = ClosedFrom("2027-02-10", "2027-02-11");
        Must(schedule.Load(period, Loading.Replaces, WorkingBranch, Noon));
        var longer = Period.Create(period.Id, period.FirstDay, Date("2027-02-15"), hours: null).Value;

        Must(schedule.Load(longer, Loading.Replaces, WorkingBranch, At("2027-02-11 12:00")));

        await Assert.That(schedule.Periods.Single()).IsEqualTo(longer);
    }

    /// <summary>Only a closure that nobody knows when ends is told apart, also when one that had an end loses it.</summary>
    [Test]
    public async Task ClosureThatLosesItsEnd_IsTold_AndOneWithAnEndIsNot()
    {
        var schedule = Working();
        var closure = ClosedFrom("2027-02-20", "2027-02-25");
        Must(schedule.Load(closure, Loading.Replaces, WorkingBranch, Noon));
        await Assert.That(schedule.Events().OfType<ScheduleClosedWithoutEnd>()).IsEmpty();

        Must(
            schedule.Load(
                Period.Create(closure.Id, closure.FirstDay, lastDay: null, hours: null).Value,
                Loading.Replaces,
                WorkingBranch,
                Noon
            )
        );

        await Assert.That(schedule.Events().OfType<ScheduleClosedWithoutEnd>()).Count().IsEqualTo(1);
    }

    [Test]
    public async Task DateAndHolidayOfToday_MayStillChange()
    {
        var schedule = Working();
        Holiday today = new("AR", "carnival", Date("2027-02-10"));
        Must(schedule.Answer(today, DayPlan.Closed, Loading.LeavesWhatThereIs, WorkingBranch, Noon));
        await Assert.That(schedule.Stands(today, HolidayAnswer.Closed)).IsTrue();

        Must(schedule.Unload(today.Day, isInService: true, Noon));

        await Assert.That(schedule.Dates).IsEmpty();
    }

    [Test]
    [Arguments("2027-02-10", "branches.schedule.next_hours_not_ahead")]
    [Arguments("2027-02-11", null)]
    [Arguments("2029-02-10", null)]
    [Arguments("2029-02-11", "branches.schedule.date_too_far")]
    public async Task NextHours_BeginFromTomorrowOn_AndNotTooFar(string from, string? refused)
    {
        var planned = Working()
            .PlanNext(new(HoursOf(Day("10:00-14:00")), Date(from)), WorkingBranch, EveryService, Noon);

        await Assert.That(planned.IsFailure ? planned.Error.Code : null).IsEqualTo(refused);
    }

    /// <summary>What closes it stays when it becomes a food truck, so it is not among what is lost.</summary>
    [Test]
    public async Task WhatIsLostOnTheRoad_IsWhatHasHours_AndDidNotPass()
    {
        var schedule = Working();
        Must(schedule.Load(ClosedOn("2027-03-01"), Loading.Replaces, WorkingBranch, Noon));
        Must(schedule.Load(On("2027-02-10", Day("10:00-14:00")), Loading.Replaces, WorkingBranch, Noon));
        Must(schedule.Load(On("2027-03-02", Day("10:00-14:00")), Loading.Replaces, WorkingBranch, Noon));
        Must(schedule.Load(ClosedFrom("2027-04-01", "2027-04-02"), Loading.Replaces, WorkingBranch, Noon));
        var open = Period
            .Create(PeriodId.New(), Date("2027-05-01"), Date("2027-05-02"), HoursOf(Day("10:00-14:00")))
            .Value;
        Must(schedule.Load(open, Loading.Replaces, WorkingBranch, Noon));

        var lost = schedule.LostOnTheRoad(At("2027-02-11 12:00"));

        await Assert.That(lost).IsEqualTo(new LostHours(Week: true, NextWeek: false, Dates: 1, Periods: 1));
    }

    private static Schedule Working()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, Noon);
        Must(schedule.Plan(HoursOf(Day("09:00-23:00")), WorkingBranch, EveryService, Noon));
        return schedule;
    }

    private static string Days(IEnumerable<DateOnly> days) =>
        string.Join(',', days.Select(day => day.ToString("MM-dd", CultureInfo.InvariantCulture)));
}
