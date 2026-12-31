using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Schedules.Events;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>What is loaded for one date, and what is changed at the moment. 10 February 2027 is a Wednesday.</summary>
public sealed class DatesAndPausesTests
{
    private static readonly DateTimeOffset Noon = At("2027-02-10 12:00");

    [Test]
    [Arguments("2027-02-09", "branches.schedule.date_passed")]
    [Arguments("2027-02-10", null)]
    [Arguments("2029-02-10", null)]
    [Arguments("2029-02-11", "branches.schedule.date_too_far")]
    public async Task Date_IsLoadedFromTodayOn_AndNotTooFar(string day, string? refused)
    {
        var result = Working().Load(ClosedOn(day), Loading.Replaces, hasStops: false, isInService: true, Noon);

        await Assert.That(result.IsFailure ? result.Error.Code : null).IsEqualTo(refused);
    }

    /// <summary>At two in the morning it is still yesterday, so yesterday may be loaded.</summary>
    [Test]
    public async Task Date_OfTonight_IsStillToday()
    {
        var night = At("2027-02-11 02:00");

        await Assert
            .That(
                Working()
                    .Load(ClosedOn("2027-02-10"), Loading.Replaces, hasStops: false, isInService: true, night)
                    .IsSuccess
            )
            .IsTrue();
        await Assert
            .That(Working().Unload(Date("2027-02-09"), isInService: true, night).Error)
            .IsEqualTo(TimetableErrors.DatePassed);
    }

    [Test]
    public async Task Date_TakesThePlaceOfTheOneBefore_AndSaysItOnce()
    {
        var schedule = Working();

        Must(schedule.Load(ClosedOn("2027-02-14"), Loading.Replaces, hasStops: false, isInService: true, Noon));
        Must(schedule.Load(ClosedOn("2027-02-14"), Loading.Replaces, hasStops: false, isInService: true, Noon));
        await Assert.That(schedule.Events().OfType<ScheduleChanged>()).Count().IsEqualTo(1);

        var party = On("2027-02-14", Day("20:00-02:00"), delivery: DayHours.Closed);
        Must(schedule.Load(party, Loading.Replaces, hasStops: false, isInService: true, Noon));
        await Assert.That(schedule.Dates.Single()).IsEqualTo(party);
        await Assert.That(schedule.Events().OfType<ScheduleChanged>().Last().Schedule.Dates.Single()).IsEqualTo(party);

        Must(schedule.Unload(Date("2027-02-14"), isInService: true, Noon));
        Must(schedule.Unload(Date("2027-02-14"), isInService: true, Noon));
        await Assert.That(schedule.Dates).IsEmpty();
        await Assert.That(schedule.Events().OfType<ScheduleChanged>()).Count().IsEqualTo(3);
    }

    [Test]
    public async Task Dates_AreUpToAHundredAhead_AndTheOnesThatPassedLongAgoAreLetGo()
    {
        var schedule = Working();
        var before = At("2026-12-01 12:00");
        Must(schedule.Load(ClosedOn("2026-12-01"), Loading.Replaces, hasStops: false, isInService: true, before));
        foreach (var day in Enumerable.Range(0, Schedule.MaxDates))
            Must(
                schedule.Load(
                    new SpecialDate(Date("2027-02-10").AddDays(day), DayPlan.Closed),
                    Loading.Replaces,
                    hasStops: false,
                    isInService: true,
                    Noon
                )
            );

        await Assert.That(schedule.Dates).Count().IsEqualTo(Schedule.MaxDates);
        await Assert
            .That(
                schedule.Load(ClosedOn("2028-01-01"), Loading.Replaces, hasStops: false, isInService: true, Noon).Error
            )
            .IsEqualTo(TimetableErrors.TooManyDates);
        Must(
            schedule.Load(
                On("2027-02-10", Day("09:00-13:00")),
                Loading.Replaces,
                hasStops: false,
                isInService: true,
                Noon
            )
        );
    }

    [Test]
    [Arguments("2027-02-10 12:00", TimetableErrors.LiveEndPassedCode)]
    [Arguments("2027-02-10 12:01", null)]
    [Arguments("2027-02-11 05:00", null)]
    [Arguments("2027-02-11 05:01", TimetableErrors.LiveTooLateCode)]
    public async Task Change_EndsAfterNow_AndWithTheDayOfWorkAtTheLatest(string until, string? refusal)
    {
        var result = Working().Change(Paused("2027-02-10 12:00", until), hasStops: false, Noon);

        await Assert.That(result.IsSuccess ? null : result.Error.Code).IsEqualTo(refusal);
    }

    [Test]
    public async Task SecondChangeOfTheSame_EndsTheFirst_AndLeavesTheOthers()
    {
        var schedule = Working();
        var delivery = Paused("2027-02-10 12:00", "2027-02-10 14:00", Service.Delivery);
        var all = Paused("2027-02-10 12:00", "2027-02-10 14:00");
        Must(schedule.Change(delivery, hasStops: false, Noon));
        Must(schedule.Change(all, hasStops: false, Noon));

        var later = At("2027-02-10 12:30");
        Must(schedule.Change(Opened("2027-02-10 12:30", "2027-02-10 15:00", Service.Delivery), hasStops: false, later));

        await Assert.That(schedule.Live.Single(change => change.Id == delivery.Id).End).IsEqualTo(later);
        await Assert.That(schedule.Live.Single(change => change.Id == all.Id).EndedAt).IsNull();
        await Assert
            .That(
                schedule
                    .Events()
                    .OfType<SchedulePaused>()
                    .Select(paused => paused.Scope)
                    .SequenceEqual([LiveScope.Delivery, LiveScope.All])
            )
            .IsTrue();
        await Assert.That(schedule.Events().OfType<ScheduleLiveChanged>().Last().Schedule.InForce).Count().IsEqualTo(2);
    }

    /// <summary>Whoever ends an old one late never ends the next, nor changes when it had ended.</summary>
    [Test]
    public async Task EndingAnOldChange_LeavesTheNewerOne()
    {
        var schedule = Working();
        var first = Paused("2027-02-10 12:00", "2027-02-10 13:00");
        var second = Paused("2027-02-10 12:30", "2027-02-10 14:00");
        Must(schedule.Change(first, hasStops: false, Noon));
        Must(schedule.Change(second, hasStops: false, At("2027-02-10 12:30")));
        var told = schedule.Events().Count;

        Must(schedule.End(first.Id, isOpen: false, hasStops: false, At("2027-02-10 12:45")));
        await Assert.That(schedule.Live.Single(change => change.Id == second.Id).EndedAt).IsNull();
        await Assert.That(schedule.Events()).Count().IsEqualTo(told);

        Must(schedule.End(second.Id, isOpen: false, hasStops: false, At("2027-02-10 12:50")));
        await Assert.That(schedule.Live.Single(change => change.Id == second.Id).End).IsEqualTo(At("2027-02-10 12:50"));
        await Assert
            .That(schedule.End(second.Id, isOpen: true, hasStops: false, Noon).Error)
            .IsEqualTo(TimetableErrors.LiveNotFound);
        await Assert
            .That(schedule.End(LiveChangeId.New(), isOpen: false, hasStops: false, Noon).Error)
            .IsEqualTo(TimetableErrors.LiveNotFound);
    }

    /// <summary>The clock of the server that made the first one was ahead: the second one was done later, and wins.</summary>
    [Test]
    public async Task LastThingThatWasDone_Wins_WhateverTheClocksSay()
    {
        var schedule = Working();
        var ahead = Noon.AddMilliseconds(40);
        Must(
            schedule.Change(
                Opened("2027-02-10 14:00", "2027-02-10 18:00", Service.Delivery) with
                {
                    From = ahead,
                },
                hasStops: false,
                ahead
            )
        );

        var paused = schedule.Change(Paused("2027-02-10 12:00", "2027-02-10 13:00"), hasStops: false, Noon).Value;

        await Assert.That(paused.From).IsEqualTo(ahead.AddMicroseconds(1));
        await Assert
            .That(schedule.AsTimetable(hasStops: false).Ask(paused.From).Services[Service.Delivery].IsOpen)
            .IsFalse();
        await Assert.That(schedule.Events().OfType<ScheduleLiveChanged>().Last().Schedule.InForce).Count().IsEqualTo(2);
    }

    /// <summary>It began while the closure waited for its turn, with a later instant than the one of the closure.</summary>
    [Test]
    public async Task ChangeThatBeganWhileOneWaited_IsEndedToo()
    {
        var schedule = Working();
        var later = Noon.AddMilliseconds(5);
        Must(
            schedule.Change(
                Paused("2027-02-10 12:00", "2027-02-10 14:00") with
                {
                    From = later,
                },
                hasStops: false,
                later
            )
        );

        schedule.EndAll(isInService: true, Noon);

        await Assert.That(schedule.Live.Single().IsInForceAt(later)).IsFalse();
        await Assert.That(schedule.Live.Single().IsInForceAt(At("2027-02-10 13:00"))).IsFalse();
    }

    [Test]
    public async Task ChangesThatEndedDaysAgo_AreLetGo_AndAClosureEndsAll()
    {
        var schedule = Working();
        Must(schedule.Change(Paused("2027-02-10 12:00", "2027-02-10 13:00"), hasStops: false, Noon));
        var later = At("2027-02-13 12:00");
        Must(schedule.Change(Paused("2027-02-13 12:00", "2027-02-13 13:00"), hasStops: false, later));

        schedule.EndAll(isInService: true, later);

        await Assert.That(schedule.Live.Single().End).IsEqualTo(later);
    }

    /// <summary>Others knew it as paused until the night, and nothing goes on in one that is closed for good.</summary>
    [Test]
    public async Task PauseThatAClosureEnds_IsTold_Once()
    {
        var schedule = Working();
        Must(schedule.Change(Paused("2027-02-10 12:00", "2027-02-10 23:00"), hasStops: false, Noon));
        var before = schedule.Events().OfType<ScheduleLiveChanged>().Count();

        schedule.EndAll(isInService: true, Noon.AddMinutes(5));
        schedule.EndAll(isInService: true, Noon.AddMinutes(6));

        var told = schedule.Events().OfType<ScheduleLiveChanged>().Skip(before).Single();
        await Assert.That(told.Schedule.InForce).IsEmpty();
    }

    [Test]
    public async Task FoodTruck_IsPausedButNotOpenedWithoutAPlace()
    {
        var schedule = Working();

        await Assert
            .That(schedule.Change(Opened("2027-02-10 12:00", "2027-02-10 13:00"), hasStops: true, Noon).Error)
            .IsEqualTo(StopErrors.NeedsAPlace);
        await Assert
            .That(schedule.Change(Paused("2027-02-10 12:00", "2027-02-10 13:00"), hasStops: true, Noon).IsSuccess)
            .IsTrue();
    }

    [Test]
    [Arguments(40, null, false, "2027-02-10 12:40")]
    [Arguments(null, "2027-02-10 14:00", false, "2027-02-10 14:00")]
    [Arguments(null, null, true, "2027-02-11 05:00")]
    [Arguments(null, null, false, null)]
    [Arguments(40, null, true, null)]
    [Arguments(40, "2027-02-10 14:00", false, null)]
    [Arguments(0, null, false, null)]
    [Arguments(-5, null, false, null)]
    public async Task End_IsSaidInOneWay(int? minutes, string? until, bool restOfDay, string? expected)
    {
        var end = LiveEnd.Create(minutes, until is null ? null : At(until), restOfDay);

        await Assert.That(end.IsSuccess).IsEqualTo(expected is not null);
        if (expected is not null)
            await Assert.That(end.Value.Of(Noon, At("2027-02-11 05:00"))).IsEqualTo(At(expected));
    }

    /// <summary>A number of minutes that no clock reaches is too late, and no failure of ours.</summary>
    [Test]
    public async Task MoreMinutesThanADayHas_AreTooLate()
    {
        var until = LiveEnd.Create(int.MaxValue, until: null, restOfDay: false).Value.Of(Noon, At("2027-02-11 05:00"));

        var refused = Working()
            .Change(Paused("2027-02-10 12:00", "2027-02-10 13:00") with { Until = until }, hasStops: false, Noon);

        await Assert.That(refused.Error).IsEqualTo(TimetableErrors.LiveTooLate);
    }

    [Test]
    public async Task ReasonOfAClosure_IsToldWhileItIsClosedByIt()
    {
        var holidays = ClosedOn("2026-12-30") with { Reason = new ClosingReasonCode("vacation") };
        var broken = Paused("2026-12-29 20:00", "2026-12-29 21:00") with
        {
            Reason = new ClosingReasonCode("technical_problem"),
        };
        var timetable = TimetableBuilder.Palermo with { Dates = TimetableBuilder.Dates(holidays), Live = [broken] };

        await Assert.That(timetable.Ask("2026-12-29 20:30").Branch.Reason?.Value).IsEqualTo("technical_problem");
        await Assert.That(timetable.Ask("2026-12-29 21:30").Branch.Reason).IsNull();
        await Assert
            .That(timetable.Ask("2026-12-30 12:00").Services[Service.Delivery].Reason?.Value)
            .IsEqualTo("vacation");
        await Assert.That(timetable.Ask("2026-12-31 07:00").Branch.Reason).IsNull();
    }

    [Test]
    public async Task ScheduleThatLeaves_SaysItsDates_AndWhatIsInForce_AndNoReason()
    {
        var pause = Paused("2027-02-10 12:00", "2027-02-10 13:00", Service.Delivery) with
        {
            Reason = new ClosingReasonCode("vacation"),
        };
        ScheduleFacts facts = new(
            [],
            Hours: null,
            Next: null,
            [],
            [],
            [On("2027-02-14", Day("20:00-02:00"), delivery: DayHours.AllDay)],
            [pause]
        );

        var told = new ScheduleLiveChangedPublisher().Map(new(BranchId.New(), Noon, facts)).Schedule;

        await Assert.That(told.SpecialDates.Single().Shifts.Single()).IsEqualTo(new(new(20, 0), new(2, 0)));
        await Assert
            .That((told.SpecialDates[0].Services[0].Service, told.SpecialDates[0].Services[0].IsAllDay))
            .IsEqualTo(("delivery", true));
        await Assert
            .That(told.InForce.Single())
            .IsEqualTo(new(pause.Id.Value, "delivery", IsOpen: false, pause.From, pause.Until));
    }

    private static Schedule Working()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(
            schedule.Plan(
                HoursOf(Day("09:00-13:00", "19:00-01:00")),
                hasStops: false,
                isInService: false,
                EveryService,
                Noon
            )
        );
        return schedule;
    }
}
