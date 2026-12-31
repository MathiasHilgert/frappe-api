using System.Globalization;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Schedules.Events;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>Days in a row, and hours that count from a day to come. 10 February 2027 is a Wednesday.</summary>
public sealed class PeriodsTests
{
    private static readonly DateTimeOffset Noon = At("2027-02-10 12:00");

    [Test]
    [Arguments("2027-02-09", "2027-02-20", "branches.schedule.period_passed")]
    [Arguments("2027-02-10", "2027-02-10", null)]
    [Arguments("2027-02-10", null, null)]
    [Arguments("2029-02-10", "2029-02-10", null)]
    [Arguments("2029-02-10", "2029-02-11", "branches.schedule.date_too_far")]
    [Arguments("2029-02-11", null, "branches.schedule.date_too_far")]
    public async Task NewPeriod_StartsTodayOrLater_AndNotTooFar(string first, string? last, string? refused)
    {
        var result = Put(Working(), ClosedFrom(first, last));

        await Assert.That(result.IsFailure ? result.Error.Code : null).IsEqualTo(refused);
    }

    [Test]
    [Arguments("2027-02-18", "2027-02-19", false)]
    [Arguments("2027-02-20", "2027-02-20", true)]
    [Arguments("2027-02-25", "2027-02-27", true)]
    [Arguments("2027-03-01", "2027-03-01", true)]
    [Arguments("2027-03-02", null, false)]
    [Arguments("2027-02-11", null, true)]
    public async Task TwoPeriods_NeverHoldTheSameDay(string first, string? last, bool overlaps)
    {
        var schedule = Working();
        Must(Put(schedule, ClosedFrom("2027-02-20", "2027-03-01")));

        var result = Put(schedule, ClosedFrom(first, last));

        await Assert.That(result.IsFailure).IsEqualTo(overlaps);
        if (overlaps)
            await Assert.That(result.Error).IsEqualTo(TimetableErrors.PeriodOverlaps);
    }

    /// <summary>What was said of the days that are of nobody else stays.</summary>
    [Test]
    [Arguments("2027-02-20", "2027-03-01", "2027-02-20..2027-03-01")]
    [Arguments("2027-02-15", "2027-02-22", "2027-02-15..2027-02-22 2027-02-23..2027-03-01")]
    [Arguments("2027-02-25", "2027-03-10", "2027-02-20..2027-02-24 2027-02-25..2027-03-10")]
    [Arguments("2027-02-23", "2027-02-24", "2027-02-20..2027-02-22 2027-02-23..2027-02-24 2027-02-25..2027-03-01")]
    [Arguments("2027-02-11", null, "2027-02-11..")]
    [Arguments("2027-03-02", "2027-03-03", "2027-02-20..2027-03-01 2027-03-02..2027-03-03")]
    public async Task PeriodThatReplaces_TakesItsDays_AndLeavesTheOthers(string first, string? last, string expected)
    {
        var schedule = Working();
        Must(Put(schedule, ClosedFrom("2027-02-20", "2027-03-01")));

        Must(Put(schedule, ClosedFrom(first, last), Loading.Replaces));

        await Assert.That(Written(schedule)).IsEqualTo(expected);
        await Assert
            .That(schedule.Periods.Select(period => period.Id).Distinct())
            .Count()
            .IsEqualTo(schedule.Periods.Count);
    }

    /// <summary>Whoever comes back from holidays sooner, or later, says when: the days that passed stay.</summary>
    [Test]
    public async Task PeriodThatBegan_KeepsItsFirstDay_AndMayEndAnotherDay()
    {
        var schedule = Working();
        var holidays = ClosedFrom("2027-02-10", "2027-02-20");
        Must(Put(schedule, holidays));
        var later = At("2027-02-15 12:00");

        Must(
            schedule.Load(
                Same(holidays, "2027-02-10", "2027-02-17"),
                Loading.LeavesWhatThereIs,
                hasStops: false,
                isInService: true,
                later
            )
        );
        await Assert.That(Written(schedule)).IsEqualTo("2027-02-10..2027-02-17");
        await Assert
            .That(
                schedule
                    .Load(
                        Same(holidays, "2027-02-12", "2027-02-17"),
                        Loading.LeavesWhatThereIs,
                        hasStops: false,
                        isInService: true,
                        later
                    )
                    .Error
            )
            .IsEqualTo(TimetableErrors.PeriodPassed);

        Must(schedule.Unload(holidays.Id, isInService: true, later));
        await Assert.That(Written(schedule)).IsEqualTo("2027-02-10..2027-02-14");
        await Assert
            .That(schedule.Unload(holidays.Id, isInService: true, later).Error)
            .IsEqualTo(TimetableErrors.PeriodPassed);
        Must(schedule.Unload(PeriodId.New(), isInService: true, later));
    }

    [Test]
    public async Task PeriodThatDidNotBegin_IsTakenAwayWhole_AndTheSameAgainIsNotTold()
    {
        var schedule = Working();
        var holidays = ClosedFrom("2027-02-20", last: null);
        Must(Put(schedule, holidays));
        Must(Put(schedule, holidays));
        await Assert.That(schedule.Events().OfType<ScheduleChanged>()).Count().IsEqualTo(1);

        Must(schedule.Unload(holidays.Id, isInService: true, Noon));

        await Assert.That(schedule.Periods).IsEmpty();
        await Assert.That(schedule.Events().OfType<ScheduleChanged>()).Count().IsEqualTo(2);
    }

    [Test]
    public async Task Periods_AreUpToTenAhead_AndTheOnesThatPassedLongAgoAreLetGo()
    {
        var schedule = Working();
        foreach (var month in Enumerable.Range(0, Schedule.MaxPeriods))
        {
            var day = Date("2027-02-10").AddMonths(month);
            Must(Put(schedule, Period.Create(PeriodId.New(), day, day, hours: null).Value));
        }

        await Assert
            .That(Put(schedule, ClosedFrom("2028-06-01", last: null)).Error)
            .IsEqualTo(TimetableErrors.TooManyPeriods);
        Must(
            schedule.Load(
                ClosedFrom("2028-06-01", last: null),
                Loading.LeavesWhatThereIs,
                hasStops: false,
                isInService: true,
                At("2027-06-30 12:00")
            )
        );
        await Assert.That(schedule.Periods[0].FirstDay).IsEqualTo(Date("2027-05-10"));
    }

    [Test]
    public async Task NextHours_AreTheNormalOnes_FromTheirDayOn()
    {
        var schedule = Working();
        var summer = HoursOf(Day("18:00-02:00"));
        var next = new NextHours(summer, Date("2027-03-01"));

        await Assert
            .That(PlanNext(schedule, next with { From = Date("2027-02-10") }).Error)
            .IsEqualTo(TimetableErrors.NextHoursNotAhead);
        await Assert
            .That(PlanNext(schedule, next with { From = Date("2029-02-11") }).Error)
            .IsEqualTo(TimetableErrors.DateTooFar);
        await Assert
            .That(PlanNext(schedule, next with { Hours = HoursOf(DayHours.Closed) }).Error)
            .IsEqualTo(BranchErrors.RequiredInService);
        Must(PlanNext(schedule, next));
        Must(PlanNext(schedule, next));
        await Assert.That(schedule.Events().OfType<ScheduleChanged>()).Count().IsEqualTo(1);
        await Assert.That(schedule.AsTimetable(hasStops: false).Ask("2027-02-28 10:00").Branch.IsOpen).IsTrue();
        await Assert.That(schedule.AsTimetable(hasStops: false).Ask("2027-03-01 10:00").Branch.IsOpen).IsFalse();

        // Nobody touched it when their day came: the next change finds them as the normal ones.
        Must(schedule.UnplanNext(isInService: true, EveryService, At("2027-03-05 12:00")));
        await Assert.That((schedule.Hours, schedule.NextHours, schedule.NextHoursFrom)).IsEqualTo((summer, null, null));
    }

    [Test]
    public async Task NextHours_AreTakenBackBeforeTheirDay()
    {
        var schedule = Working();
        var normal = schedule.Hours;
        Must(PlanNext(schedule, new(HoursOf(Day("18:00-02:00")), Date("2027-03-01"))));

        Must(schedule.UnplanNext(isInService: true, EveryService, Noon));
        Must(schedule.UnplanNext(isInService: true, EveryService, Noon));

        await Assert.That((schedule.Hours, schedule.NextHours)).IsEqualTo((normal, null));
        await Assert.That(schedule.Events().OfType<ScheduleChanged>()).Count().IsEqualTo(2);
    }

    [Test]
    public async Task ReasonOfAPeriod_IsToldWhileItIsClosedByIt()
    {
        var works = Period
            .Create(PeriodId.New(), Date("2026-12-30"), Date("2026-12-31"), hours: null, new ClosingReasonCode("works"))
            .Value;
        var timetable = TimetableBuilder.Palermo with { Periods = [works] };

        await Assert.That(timetable.Ask("2026-12-30 12:00").Branch.Reason?.Value).IsEqualTo("works");
        await Assert.That(timetable.Ask("2027-01-01 07:00").Branch.Reason).IsNull();
    }

    [Test]
    public async Task ScheduleThatLeaves_SaysItsPeriods_AndItsNextHours()
    {
        var summer = HoursOf(Day("18:00-02:00"));
        var open = Period.Create(PeriodId.New(), Date("2027-03-01"), Date("2027-03-02"), summer).Value;
        ScheduleFacts facts = new(
            [],
            Hours: null,
            new(summer, Date("2027-04-01")),
            [ClosedFrom("2027-02-20", last: null), open],
            [],
            [],
            []
        );

        var told = new ScheduleChangedPublisher().Map(new(BranchId.New(), Noon, facts)).Schedule;

        await Assert.That(told.NextHours!.From).IsEqualTo(Date("2027-04-01"));
        await Assert.That(told.NextHours.Hours.Week[0].Shifts.Single()).IsEqualTo(new(new(18, 0), new(2, 0)));
        await Assert.That(told.Periods[0]).IsEqualTo(new(Date("2027-02-20"), LastDay: null, Hours: null));
        await Assert.That(told.Periods[1].Hours).IsNotNull();
    }

    /// <summary>Nobody touched them when their day came, and they are the normal ones for everybody.</summary>
    [Test]
    public async Task NextHours_AreTheNormalOnes_ForWhatIsToldAndForWhatABranchNeeds()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var hours = HoursOf(Day("09:00-13:00"));
        Must(schedule.Plan(HoursOf(DayHours.Closed), hasStops: false, isInService: false, EveryService, Noon));
        Must(
            schedule.PlanNext(new(hours, Date("2027-02-11")), hasStops: false, isInService: false, EveryService, Noon)
        );

        await Assert.That(schedule.OpensFor(EveryService, Date("2027-02-10"))).IsFalse();
        await Assert.That(schedule.OpensFor(EveryService, Date("2027-02-11"))).IsTrue();
        schedule.Launch(At("2027-02-15 12:00"));

        var told = schedule.Events().OfType<ScheduleChanged>().Single().Schedule;
        await Assert.That((told.Hours, told.Next)).IsEqualTo((hours, null));
    }

    /// <summary>The day ends later since the next hours begin, and the week that would come back is cut by it.</summary>
    [Test]
    public async Task HoursThatNoLongerFitTheirDay_DoNotComeBack()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(schedule.Plan(HoursOf(Day("06:00-12:00")), hasStops: false, isInService: true, EveryService, Noon));
        Must(PlanNext(schedule, new(HoursOf(Day("11:00-23:00")), Date("2027-02-11"))));
        Must(schedule.EndDayAt(new(10, 0), hasStops: false, isInService: true, Noon));

        var refused = schedule.UnplanNext(isInService: true, EveryService, Noon);

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.DayEndCrossesCode);
        await Assert.That(schedule.HoursOn(Date("2027-02-11")).Hours).IsEqualTo(HoursOf(Day("11:00-23:00")));
    }

    /// <summary>The week was loaded for a day that ends at three, which begins tomorrow: nothing of it changes when the next one goes.</summary>
    [Test]
    public async Task HoursThatWereLoadedForTheNewEndOfTheDay_ComeBack()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var hours = HoursOf(Day("04:00-12:00")) with
        {
            Moments = [Moment.Create(new("breakfast"), [DayOfWeek.Monday], Shift("04:00-08:00")).Value],
        };
        Must(schedule.EndDayAt(new(3, 0), hasStops: false, isInService: true, Noon));
        Must(schedule.Plan(hours, hasStops: false, isInService: true, EveryService, Noon));
        Must(PlanNext(schedule, new(HoursOf(Day("12:00-23:00")), Date("2027-03-01"))));

        Must(schedule.UnplanNext(isInService: true, EveryService, Noon));

        await Assert.That(schedule.HoursOn(Date("2027-03-01"))).IsEqualTo((hours, null));
    }

    /// <summary>The next hours were to begin with the new end of the day. Moved to March, the week of now would pass it until then.</summary>
    [Test]
    public async Task NextHoursThatAreMovedLater_LeaveNoWeekThatPassesTheEndOfTheDay()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var (hours, next) = (HoursOf(Day("20:00-03:00")), HoursOf(Day("12:00-23:00")));
        Must(schedule.Plan(hours, hasStops: false, isInService: true, EveryService, Noon));
        Must(PlanNext(schedule, new(next, Date("2027-02-11"))));
        Must(schedule.EndDayAt(new(2, 0), hasStops: false, isInService: true, Noon));

        var refused = PlanNext(schedule, new(next, Date("2027-03-01")));
        var others = PlanNext(schedule, new(HoursOf(Day("12:00-22:00")), Date("2027-02-11")));

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.DayEndCrossesCode);
        await Assert.That(others.IsSuccess).IsTrue();
    }

    /// <summary>With a day that ends at eleven, a breakfast from six would be of the next morning.</summary>
    [Test]
    public async Task Breakfast_DoesNotComeBackAtNight()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var hours = HoursOf(DayHours.AllDay) with
        {
            Moments = [Moment.Create(new("breakfast"), [DayOfWeek.Thursday], Shift("06:00-10:00")).Value],
        };
        Must(schedule.Plan(hours, hasStops: false, isInService: true, EveryService, Noon));
        Must(PlanNext(schedule, new(HoursOf(Day("12:00-23:00")), Date("2027-02-11"))));
        Must(schedule.EndDayAt(new(11, 0), hasStops: false, isInService: true, Noon));

        var refused = schedule.UnplanNext(isInService: true, EveryService, Noon);

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.DayEndCrossesCode);
    }

    /// <summary>The tenth began at five and ended at ten, so a date from six was fine: it has nothing to do with the week.</summary>
    [Test]
    public async Task NextHours_AreTakenBack_WhateverTheOldDatesSay()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var before = At("2027-02-09 12:00");
        Must(schedule.Plan(HoursOf(Day("11:00-20:00")), hasStops: false, isInService: true, EveryService, before));
        Must(schedule.EndDayAt(new(10, 0), hasStops: false, isInService: true, before));
        Must(
            schedule.Load(
                TimetableBuilder.On("2027-02-10", Day("06:00-12:00")),
                Loading.Replaces,
                hasStops: false,
                isInService: true,
                before
            )
        );
        var later = At("2027-02-20 12:00");
        Must(
            schedule.PlanNext(
                new(HoursOf(Day("12:00-23:00")), Date("2027-02-25")),
                hasStops: false,
                isInService: true,
                EveryService,
                later
            )
        );

        var taken = schedule.UnplanNext(isInService: true, EveryService, later);

        await Assert.That(taken.IsSuccess).IsTrue();
    }

    [Test]
    public async Task OnlyHoursOfABranchInService_AreNotTakenBack()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(PlanNext(schedule, new(HoursOf(Day("09:00-13:00")), Date("2027-02-11"))));

        await Assert
            .That(schedule.UnplanNext(isInService: true, EveryService, Noon).Error)
            .IsEqualTo(BranchErrors.RequiredInService);
        Must(schedule.UnplanNext(isInService: false, EveryService, Noon));
    }

    /// <summary>The days it was closed are of the past, whatever is said now of the ones to come.</summary>
    [Test]
    public async Task PeriodThatBegan_IsNotMovedAhead()
    {
        var schedule = Working();
        var holidays = ClosedFrom("2027-02-10", "2027-02-20");
        Must(Put(schedule, holidays));

        var moved = schedule.Load(
            Same(holidays, "2027-02-18", "2027-02-25"),
            Loading.Replaces,
            hasStops: false,
            isInService: true,
            At("2027-02-15 12:00")
        );

        await Assert.That(moved.Error).IsEqualTo(TimetableErrors.PeriodPassed);
    }

    [Test]
    public async Task ClosureWithNoEnd_IsCountedOnce()
    {
        var schedule = Working();
        var closure = ClosedFrom("2027-02-20", last: null);
        Must(Put(schedule, closure));
        Must(Put(schedule, Period.Create(closure.Id, Date("2027-02-22"), lastDay: null, hours: null).Value));
        Must(Put(schedule, ClosedFrom("2027-02-11", "2027-02-12")));

        await Assert.That(schedule.Events().OfType<ScheduleClosedWithoutEnd>()).Count().IsEqualTo(1);
    }

    /// <summary>A new branch like another one works in the same weeks, and nothing that was said of a day is of it.</summary>
    [Test]
    [Arguments("2027-02-10 12:00", false)]
    [Arguments("2027-03-02 12:00", true)]
    public async Task ScheduleLikeAnother_TakesItsWeeksAndTheEndOfItsDay_AndNothingElse(
        string at,
        bool haveTheNextOnesBegun
    )
    {
        var other = Working();
        var next = HoursOf(Day("20:00-02:00"));
        Must(PlanNext(other, new(next, Date("2027-03-01"))));
        Must(other.EndDayAt(Time("06:00"), hasStops: false, isInService: true, Noon));
        Must(Put(other, ClosedFrom("2027-02-20", "2027-02-25")));
        Must(other.Load(ClosedOn("2027-02-27"), Loading.Replaces, hasStops: false, isInService: true, Noon));
        Must(other.Change(Paused("2027-02-10 12:00", "2027-02-10 13:00"), hasStops: false, Noon));

        var like = Schedule.Like(other, BranchId.New(), BuenosAires, At(at));

        await Assert.That(like.Hours).IsEqualTo(haveTheNextOnesBegun ? next : other.Hours);
        await Assert.That(like.NextHours).IsEqualTo(haveTheNextOnesBegun ? null : next);
        await Assert.That(like.AsTimetable(hasStops: false).Rules.Single().EndsAt).IsEqualTo(Time("06:00"));
        await Assert.That((like.Dates.Count, like.Periods.Count, like.Live.Count)).IsEqualTo((0, 0, 0));
        await Assert.That(like.Events()).IsEmpty();
    }

    private static Schedule Working()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(schedule.Plan(HoursOf(Day("09:00-13:00")), hasStops: false, isInService: false, EveryService, Noon));
        return schedule;
    }

    private static Platform.Primitives.Result Put(
        Schedule schedule,
        Period period,
        Loading loading = Loading.LeavesWhatThereIs
    ) => schedule.Load(period, loading, hasStops: false, isInService: true, Noon);

    private static Platform.Primitives.Result PlanNext(Schedule schedule, NextHours next) =>
        schedule.PlanNext(next, hasStops: false, isInService: true, EveryService, Noon);

    private static Period Same(Period period, string first, string last) =>
        Period.Create(period.Id, Date(first), Date(last), hours: null).Value;

    private static string Written(Schedule schedule) =>
        string.Join(
            ' ',
            schedule.Periods.Select(period =>
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{period.FirstDay:yyyy-MM-dd}..{period.LastDay:yyyy-MM-dd}"
                )
            )
        );
}
