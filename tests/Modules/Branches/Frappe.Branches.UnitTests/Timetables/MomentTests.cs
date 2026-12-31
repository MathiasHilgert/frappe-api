using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>Breakfast, lunch and the rest: they inform, inside the hours of the branch. 29 December 2026 is a Tuesday.</summary>
public sealed class MomentTests
{
    private static readonly Timetable Open = TimetableBuilder.Palermo;
    private static readonly DateTimeOffset Noon = At("2026-12-29 12:00");

    [Test]
    [Arguments("12:00-13:00", true)]
    [Arguments("09:00-13:00", true)]
    [Arguments("19:00-01:00", true)]
    [Arguments("23:00-00:30", true)]
    [Arguments("00:15-00:45", true)]
    [Arguments("00:00-01:00", true)]
    [Arguments("00:30-01:30", false)]
    [Arguments("04:59-10:00", false)]
    [Arguments("08:59-10:00", false)]
    [Arguments("12:00-13:01", false)]
    [Arguments("12:00-20:00", false)]
    [Arguments("15:00-16:00", false)]
    public async Task Moment_IsInsideTheHoursOfTheBranch(string shift, bool isInside)
    {
        var accepted = Open.Accepts(HoursOf(Day("09:00-13:00", "19:00-01:00")) with { Moments = [Lunch(shift)] });

        await Assert
            .That(accepted.IsSuccess ? null : accepted.Error.Code)
            .IsEqualTo(isInside ? null : TimetableErrors.MomentOutsideCode);
    }

    /// <summary>Two shifts that touch are one opening. What is open all day is, from the start of the day of work to its end.</summary>
    [Test]
    public async Task Moment_MayGoFromAShiftToTheNext_AndAnywhereInADayThatNeverCloses()
    {
        var touching = HoursOf(Day("09:00-13:00", "13:00-18:00"));
        var allDay = HoursOf(DayHours.AllDay);

        Must(Open.Accepts(touching with { Moments = [Lunch("12:00-15:00")] }));
        Must(Open.Accepts(allDay with { Moments = [Lunch("05:00-04:59")] }));
        await Assert
            .That(Open.Accepts(allDay with { Moments = [Lunch("23:00-06:00")] }).Error.Code)
            .IsEqualTo(TimetableErrors.MomentOutsideCode);
    }

    /// <summary>Only the days it says are looked at.</summary>
    [Test]
    public async Task MomentOfADayThatIsClosed_IsRefused()
    {
        var tuesdays = Only(DayOfWeek.Tuesday, "09:00-13:00");

        Must(Open.Accepts(tuesdays with { Moments = [On("lunch", "12:00-13:00", DayOfWeek.Tuesday)] }));
        var refused = Open.Accepts(
            tuesdays with
            {
                Moments = [On("lunch", "12:00-13:00", DayOfWeek.Tuesday, DayOfWeek.Friday)],
            }
        );

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.MomentOutsideCode);
        await Assert.That(refused.Error.Message).Contains("Friday").And.Contains("lunch");
    }

    [Test]
    public async Task SameMoment_IsSaidOnceForEachDay_AndTwoMayOverlap()
    {
        var hours = HoursOf(Day("09:00-23:00"));

        var twice = Hours.With(hours, [Lunch("12:00-13:00"), On("lunch", "14:00-15:00", DayOfWeek.Sunday)]);
        var many = Hours.With(
            hours,
            [.. Enumerable.Range(0, 22).Select(index => On($"moment_{index}", "12:00-13:00", DayOfWeek.Monday))]
        );
        var apart = Hours.With(
            hours,
            [
                On("lunch", "12:00-15:00", DayOfWeek.Monday),
                On("lunch", "13:00-16:00", DayOfWeek.Sunday),
                On("brunch", "11:00-14:00", DayOfWeek.Sunday),
            ]
        );

        await Assert.That(twice.Error).IsEqualTo(TimetableErrors.MomentRepeated);
        await Assert.That(many.Error).IsEqualTo(TimetableErrors.TooManyMoments);
        await Assert.That(apart.IsSuccess).IsTrue();
        await Assert
            .That(Moment.Create(new("lunch"), [], Shift("12:00-13:00")).Error)
            .IsEqualTo(TimetableErrors.MomentWithNoDays);
    }

    /// <summary>On a day with other hours they are cut to these, and nobody has to load them again.</summary>
    [Test]
    [Arguments("2026-12-29", "lunch 12:00-15:00, dinner 20:00-23:30")]
    [Arguments("2026-12-30", "lunch 12:00-13:00, lunch 14:00-15:00")]
    [Arguments("2026-12-31", "dinner 20:00-22:00")]
    [Arguments("2027-01-01", "")]
    [Arguments("2027-02-02", "lunch 12:00-12:30")]
    public async Task Moments_AreCutToTheHoursOfTheirDay(string day, string expected)
    {
        var week = HoursOf(Day("09:00-23:30")) with
        {
            Moments = [Lunch("12:00-15:00"), On("dinner", "20:00-23:30", [.. Week.Days])],
        };
        var timetable = Of(week) with
        {
            Dates = Dates(
                TimetableBuilder.On("2026-12-30", Day("10:00-13:00", "14:00-19:00")),
                TimetableBuilder.On("2026-12-31", Day("18:00-22:00")),
                ClosedOn("2027-01-01")
            ),
            Periods =
            [
                Period
                    .Create(PeriodId.New(), Date("2027-02-01"), Date("2027-02-07"), HoursOf(Day("09:00-12:30")))
                    .Value,
            ],
        };

        await Assert.That(Say(timetable, day)).IsEqualTo(expected);
    }

    /// <summary>
    /// What starts before the day of work does is of its night, as all that is sold then: on Tuesday, half past midnight is the one from
    /// Tuesday to Wednesday.
    /// </summary>
    [Test]
    [Arguments("2026-12-29", "happy_hour 00:30-02:00")]
    [Arguments("2026-12-30", "")]
    [Arguments("2027-01-05", "happy_hour 00:30-01:00")]
    public async Task MomentAfterMidnight_IsOfTheNightOfItsDay(string day, string expected)
    {
        var week = HoursOf(Day("18:00-04:00")) with { Moments = [On("happy_hour", "00:30-02:00", DayOfWeek.Tuesday)] };
        Must(TimetableBuilder.Palermo.Accepts(week));
        var timetable = Of(week) with { Dates = Dates(TimetableBuilder.On("2027-01-05", Day("18:00-01:00"))) };

        await Assert.That(Say(timetable, day)).IsEqualTo(expected);
    }

    [Test]
    public async Task MomentAfterMidnight_OfADayWithNoNight_IsToldWhichNightItIs()
    {
        var refused = Open.Accepts(
            Only(DayOfWeek.Friday, "20:00-03:00") with
            {
                Moments = [On("happy_hour", "01:00-02:00", DayOfWeek.Saturday)],
            }
        );

        await Assert
            .That(refused.Error.Message)
            .Contains("happy_hour 01:00-02:00 is not on Saturday")
            .And.Contains("before 05:00 is of the night of the day before");
    }

    /// <summary>Another end of the day never takes a moment from the morning to the night, nor the other way round.</summary>
    [Test]
    [Arguments("06:00-10:00", 11)]
    [Arguments("01:00-03:00", 0)]
    public async Task DayEnd_NeverTakesAMomentToAnotherPartOfTheDay(string shift, int hour)
    {
        var timetable = Of(HoursOf(DayHours.AllDay) with { Moments = [On("breakfast", shift, DayOfWeek.Monday)] });

        var refused = timetable.Accepts(new DayRule(Date("2026-12-30"), BuenosAires, new(hour, 0)));

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.DayEndCrossesCode);
        await Assert.That(refused.Error.Message).Contains($"breakfast of Monday {shift}");
    }

    /// <summary>From that day on the night goes on until seven, so half past six is of the night of the day that changes.</summary>
    [Test]
    public async Task Moment_OnTheDayTheEndChanges_IsOfItsOwnNight()
    {
        var timetable = Of(
            HoursOf(DayHours.AllDay) with
            {
                Moments = [On("happy_hour", "06:00-06:30", DayOfWeek.Tuesday)],
            }
        ) with
        {
            Rules = [new(Date("2026-01-01"), BuenosAires, new(5, 0)), new(Date("2026-12-29"), BuenosAires, new(7, 0))],
        };

        var told = timetable.MomentsOf(Date("2026-12-29")).Single();

        await Assert.That(told.From).IsEqualTo(At("2026-12-30 06:00"));
    }

    /// <summary>As the day goes: the happy hour of one in the morning comes after the lunch.</summary>
    [Test]
    public async Task Moments_AreToldInTheOrderOfTheirDay()
    {
        var hours = HoursOf(Day("09:00-04:00")) with
        {
            Moments =
            [
                On("happy_hour", "01:00-03:00", DayOfWeek.Tuesday),
                On("lunch", "12:00-15:00", DayOfWeek.Tuesday),
            ],
        };

        await Assert.That(Say(Of(hours), "2026-12-29")).IsEqualTo("lunch 12:00-15:00, happy_hour 01:00-03:00");
    }

    [Test]
    public async Task MomentsOfTheNextHours_CountFromTheirDay()
    {
        var timetable = Of(HoursOf(Day("09:00-23:00")) with { Moments = [Lunch("12:00-15:00")] }) with
        {
            Next = new(HoursOf(Day("09:00-23:00")) with { Moments = [Lunch("13:00-14:00")] }, Date("2027-01-05")),
        };

        await Assert.That(Say(timetable, "2027-01-04")).IsEqualTo("lunch 12:00-15:00");
        await Assert.That(Say(timetable, "2027-01-05")).IsEqualTo("lunch 13:00-14:00");
        await Assert.That(Say(FoodTruck, "2026-12-29")).IsEqualTo(string.Empty);
    }

    /// <summary>
    /// A day that never closes has nothing that is cut, and it starts later: what was before is of the day before, where nobody
    /// loaded it.
    /// </summary>
    [Test]
    public async Task DayEnd_NeverLeavesAMomentOutside()
    {
        var timetable = Of(
            HoursOf(DayHours.AllDay) with
            {
                Moments = [On("breakfast", "06:00-10:00", DayOfWeek.Monday)],
            }
        );
        var next = Of(HoursOf(Day("09:00-23:00"))) with { Next = new(timetable.Hours!, Date("2027-01-05")) };
        DayRule Rule(string from, int hour) => new(Date(from), BuenosAires, new(hour, 0));

        var refused = timetable.Accepts(Rule("2026-12-30", 8));
        var ofTheNext = next.Accepts(Rule("2026-12-30", 8));

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.DayEndCrossesCode);
        await Assert.That(refused.Error.Message).Contains("breakfast of Monday 06:00-10:00");
        await Assert.That(ofTheNext.Error.Message).Contains("breakfast of Monday from 2027-01-05 on 06:00-10:00");
        Must(timetable.Accepts(Rule("2026-12-30", 6)));

        // They are the hours of three days, and none is a Monday.
        Must(
            (timetable with { Next = new(HoursOf(Day("09:00-23:00")), Date("2027-01-02")) }).Accepts(
                Rule("2026-12-30", 8)
            )
        );
        Must(
            (timetable with { Next = new(HoursOf(Day("09:00-23:00")), Date("2026-12-30")) }).Accepts(
                Rule("2026-12-30", 8)
            )
        );
    }

    /// <summary>They open and close nothing.</summary>
    [Test]
    public async Task Moments_ChangeNoOpening()
    {
        var hours = HoursOf(Day("09:00-13:00", "19:00-01:00"));
        foreach (var at in new[] { "2026-12-29 08:00", "2026-12-29 12:30", "2026-12-29 15:00", "2026-12-30 00:40" })
        {
            await Assert
                .That(Of(hours with { Moments = [Lunch("12:00-13:00")] }).Ask(at).Branch.Say())
                .IsEqualTo(Of(hours).Ask(at).Branch.Say());
        }
    }

    [Test]
    public async Task Moments_AreAChange_AndOthersHearThem()
    {
        var schedule = Schedule.Of(BranchId(), BuenosAires, Noon);
        var hours = HoursOf(Day("09:00-13:00"));
        Must(schedule.Plan(hours, hasStops: false, isInService: true, EveryService, Noon));
        Must(schedule.Plan(hours, hasStops: false, isInService: true, EveryService, Noon));
        Must(
            schedule.Plan(
                hours with
                {
                    Moments = [Lunch("12:00-13:00")],
                },
                hasStops: false,
                isInService: true,
                EveryService,
                Noon
            )
        );

        var told = schedule.Events().OfType<Domain.Schedules.Events.ScheduleChanged>().ToList();
        var heard = new Application.Schedules.ScheduleChangedPublisher().Map(told[^1]).Schedule.Hours!.Moments.Single();

        await Assert.That(told.Count).IsEqualTo(2);
        await Assert
            .That((heard.Moment, heard.Days.Count, heard.Hours.From))
            .IsEqualTo(("lunch", 7, new TimeOnly(12, 0)));

        static Domain.Branches.BranchId BranchId() => Domain.Branches.BranchId.New();
    }

    private static Moment Lunch(string shift) => On("lunch", shift, [.. Week.Days]);

    private static Moment On(string code, string shift, params DayOfWeek[] days) =>
        Moment.Create(new MomentCode(code), days, Shift(shift)).Value;

    private static string Say(Timetable timetable, string day) =>
        string.Join(
            ", ",
            timetable.MomentsOf(Date(day)).Select(one => $"{one.Code.Value} {Hour(one.From)}-{Hour(one.To)}")
        );

    private static string Hour(DateTimeOffset instant) => BuenosAires.ClockAt(instant).ToString("HH:mm", null);
}
