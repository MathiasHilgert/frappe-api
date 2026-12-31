using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Holidays;

/// <summary>What a holiday does with the hours of a branch: nothing by itself, and what its owner answers. 1 May 2027 is a Saturday.</summary>
public sealed class HolidayDatesTests
{
    private static readonly DateTimeOffset Noon = At("2027-04-16 12:00");
    private static readonly DateOnly Saturday = Date("2027-05-01");
    private static readonly Holiday LabourDay = new("AR", "labour-day", Saturday);

    /// <summary>Nobody asks what is known already.</summary>
    [Test]
    [Arguments("nothing", true)]
    [Arguments("a date", false)]
    [Arguments("a closed period", false)]
    [Arguments("a period with hours", true)]
    [Arguments("a last day before", false)]
    [Arguments("a last day that day", true)]
    [Arguments("in preparation", false)]
    [Arguments("closed that weekday", true)]
    public async Task Branch_IsAsked_UnlessItIsKnown(string what, bool isAsked)
    {
        var timetable = TimetableBuilder.Palermo;
        var life = TimetableBuilder.InService;
        (timetable, life) = what switch
        {
            "a date" => (timetable with { Dates = Dates(On("2027-05-01", Day("10:00-12:00"))) }, life),
            "a closed period" => (timetable with { Periods = [ClosedFrom("2027-04-28", "2027-05-02")] }, life),
            "a period with hours" => (
                timetable with
                {
                    Periods =
                    [
                        Period
                            .Create(PeriodId.New(), Date("2027-04-28"), Date("2027-05-02"), HoursOf(Day("10:00-12:00")))
                            .Value,
                    ],
                },
                life
            ),
            "a last day before" => (timetable, life with { LastDay = Date("2027-04-30") }),
            "a last day that day" => (timetable, life with { LastDay = Saturday }),
            "in preparation" => (timetable, new BranchLife(null, null, null)),
            "closed that weekday" => (Of(Only(DayOfWeek.Monday, "10:00-12:00")), life),
            _ => (timetable, life),
        };

        await Assert.That(LabourDay.WaitsFor(timetable, life)).IsEqualTo(isAsked);
    }

    [Test]
    public async Task FoodTruck_IsAsked_OnlyWhenItGoesSomewhere()
    {
        var saturdays = FoodTruck with { Stops = [Weekly(DayOfWeek.Saturday, "12:00-15:00")] };
        var cancelled = FoodTruck with { Stops = [Weekly(DayOfWeek.Saturday, "12:00-15:00", "2027-05-01")] };

        await Assert.That(LabourDay.WaitsFor(saturdays, TimetableBuilder.InService)).IsTrue();
        await Assert.That(LabourDay.WaitsFor(cancelled, TimetableBuilder.InService)).IsFalse();
        await Assert.That(LabourDay.WaitsFor(FoodTruck, TimetableBuilder.InService)).IsFalse();
    }

    /// <summary>
    /// "As usual" follows the hours of that day, also when they change later: it leaves nothing loaded, and is refused where
    /// somebody loaded the day by hand: nobody loses hours without being told.
    /// </summary>
    [Test]
    public async Task AsUsual_TakesAwayWhatAnotherAnswerLoaded_AndNeverWhatSomebodyDid()
    {
        var schedule = Working();
        Must(
            schedule.Answer(
                LabourDay,
                DayPlan.Closed,
                Loading.LeavesWhatThereIs,
                hasStops: false,
                isInService: true,
                Noon
            )
        );
        var closed = schedule.Dates.Single();
        Must(
            schedule.Answer(LabourDay, plan: null, Loading.LeavesWhatThereIs, hasStops: false, isInService: true, Noon)
        );
        var none = schedule.Dates.Count;

        Must(
            schedule.Load(
                On("2027-05-01", Day("10:00-12:00")),
                Loading.Replaces,
                hasStops: false,
                isInService: true,
                Noon
            )
        );
        var refused = schedule.Answer(
            LabourDay,
            plan: null,
            Loading.LeavesWhatThereIs,
            hasStops: false,
            isInService: true,
            Noon
        );

        await Assert.That((closed.Plan.IsClosed, closed.Answers)).IsEqualTo((true, LabourDay.Name));
        await Assert.That(none).IsEqualTo(0);
        await Assert.That(refused.Error).IsEqualTo(TimetableErrors.AlreadyLoaded);
        await Assert.That(schedule.Dates.Single().Plan.IsClosed).IsFalse();
    }

    /// <summary>
    /// What somebody loaded by hand, or for another holiday of that day, is not lost without being told: whoever answers says that it is
    /// replaced. What an answer to the same holiday loaded gives way to the next one.
    /// </summary>
    [Test]
    public async Task Answer_TakesThePlaceOfWhatSomebodyLoaded_OnlyWhenItSaysSo()
    {
        var schedule = Working();
        var party = On("2027-05-01", Day("10:00-12:00"));
        Must(schedule.Load(party, Loading.Replaces, hasStops: false, isInService: true, Noon));
        DayPlan hours = new(Day("12:00-17:00"), Nothing());

        var closed = Answer(DayPlan.Closed, Loading.LeavesWhatThereIs);
        var others = Answer(hours, Loading.LeavesWhatThereIs);
        var left = schedule.Dates.Single();
        Must(Answer(hours, Loading.Replaces));
        Must(Answer(DayPlan.Closed, Loading.LeavesWhatThereIs));
        var again = schedule.Dates.Single();
        Must(schedule.Load(party, Loading.Replaces, hasStops: false, isInService: true, Noon));
        Must(Answer(plan: null, Loading.Replaces));

        await Assert
            .That((closed.Error, others.Error))
            .IsEqualTo((TimetableErrors.AlreadyLoaded, TimetableErrors.AlreadyLoaded));
        await Assert.That(left).IsEqualTo(party);
        await Assert.That((again.Plan.IsClosed, again.Answers)).IsEqualTo((true, LabourDay.Name));
        await Assert.That(schedule.Dates).IsEmpty();

        Result Answer(DayPlan? plan, Loading loading) =>
            schedule.Answer(LabourDay, plan, loading, hasStops: false, isInService: true, Noon);

        static Dictionary<Service, DayHours> Nothing() => [];
    }

    [Test]
    public async Task OtherHours_AreNotOfAFoodTruck_NorOfADayThatPassed()
    {
        var schedule = Working();
        var truck = Schedule
            .Of(BranchId.New(), BuenosAires, Noon)
            .Answer(
                LabourDay,
                new(Day("12:00-17:00"), Nothing()),
                Loading.LeavesWhatThereIs,
                hasStops: true,
                isInService: true,
                Noon
            );

        await Assert.That(truck.Error).IsEqualTo(TimetableErrors.OnlyStops);
        await Assert
            .That(
                schedule
                    .Answer(
                        LabourDay,
                        DayPlan.Closed,
                        Loading.LeavesWhatThereIs,
                        hasStops: false,
                        isInService: true,
                        At("2027-05-02 12:00")
                    )
                    .Error
            )
            .IsEqualTo(TimetableErrors.DatePassed);

        static Dictionary<Service, DayHours> Nothing() => [];
    }

    /// <summary>The platform never changes hours: the day that was loaded stays, and somebody is told to look at it.</summary>
    [Test]
    public async Task HolidayThatMoved_LeavesItsDateMarked_UntilSomebodyLoadsIt()
    {
        var schedule = Working();
        Must(
            schedule.Answer(
                LabourDay,
                DayPlan.Closed,
                Loading.LeavesWhatThereIs,
                hasStops: false,
                isInService: true,
                Noon
            )
        );

        var ofAnother = schedule.LookAgainAt(new("AR-66", "labour-day", LabourDay.Day));
        var marked = schedule.LookAgainAt(LabourDay);
        var again = schedule.LookAgainAt(LabourDay);
        var other = schedule.LookAgainAt(new("AR", "christmas", Date("2027-12-25")));
        var date = schedule.Dates.Single();
        Must(schedule.Load(ClosedOn("2027-05-01"), Loading.Replaces, hasStops: false, isInService: true, Noon));

        await Assert.That((ofAnother, marked, again, other)).IsEqualTo((false, true, false, false));
        await Assert.That((date.NeedsReview, date.Plan.IsClosed)).IsEqualTo((true, true));
        await Assert
            .That((schedule.Dates.Single().NeedsReview, schedule.Dates.Single().Answers))
            .IsEqualTo((false, null));
    }

    /// <summary>It is kept that day after all: there is nothing to look at.</summary>
    [Test]
    public async Task HolidayThatCameBack_TakesTheMarkAway()
    {
        var schedule = Working();
        Must(
            schedule.Answer(
                LabourDay,
                DayPlan.Closed,
                Loading.LeavesWhatThereIs,
                hasStops: false,
                isInService: true,
                Noon
            )
        );
        schedule.LookAgainAt(LabourDay);

        schedule.IsKeptAfterAll(new("AR", "christmas", Date("2027-05-01")));
        var before = schedule.Dates.Single();
        schedule.IsKeptAfterAll(LabourDay);

        await Assert.That((before.NeedsReview, schedule.Dates.Single().NeedsReview)).IsEqualTo((true, false));
        await Assert.That(schedule.Dates.Single().Plan.IsClosed).IsTrue();
    }

    /// <summary>The last thing that somebody did counts, whether it was an answer or the day itself.</summary>
    [Test]
    [Arguments(nameof(HolidayAnswer.Closed), "nothing", true)]
    [Arguments(nameof(HolidayAnswer.Closed), "deleted", false)]
    [Arguments(nameof(HolidayAnswer.Closed), "loaded", false)]
    [Arguments(nameof(HolidayAnswer.AsUsual), "nothing", true)]
    [Arguments(nameof(HolidayAnswer.AsUsual), "loaded", false)]
    public async Task Answer_Stands_UntilItsDayIsChangedByHand(string given, string later, bool stands)
    {
        var answer = Enum.Parse<HolidayAnswer>(given);
        var schedule = Working();
        var plan = answer is HolidayAnswer.AsUsual ? null : DayPlan.Closed;
        Must(schedule.Answer(LabourDay, plan, Loading.LeavesWhatThereIs, hasStops: false, isInService: true, Noon));
        if (later is "deleted")
            Must(schedule.Unload(LabourDay.Day, isInService: true, Noon));
        else if (later is "loaded")
            Must(schedule.Load(ClosedOn("2027-05-01"), Loading.Replaces, hasStops: false, isInService: true, Noon));

        await Assert.That(schedule.Stands(LabourDay, answer)).IsEqualTo(stands);
        await Assert.That(schedule.Stands(LabourDay with { Calendar = "AR-66" }, HolidayAnswer.Closed)).IsFalse();
    }

    /// <summary>Two holidays fall on one day: "as usual" for the second one does not open what the first one closed.</summary>
    [Test]
    public async Task AsUsual_DoesNotTakeAwayTheAnswerOfAnotherHoliday()
    {
        var schedule = Working();
        Must(
            schedule.Answer(
                LabourDay,
                DayPlan.Closed,
                Loading.LeavesWhatThereIs,
                hasStops: false,
                isInService: true,
                Noon
            )
        );

        var other = schedule.Answer(
            LabourDay with
            {
                Key = "local-day",
            },
            plan: null,
            Loading.LeavesWhatThereIs,
            hasStops: false,
            isInService: true,
            Noon
        );

        await Assert.That(other.Error).IsEqualTo(TimetableErrors.AlreadyLoaded);
        await Assert.That(schedule.Stands(LabourDay, HolidayAnswer.Closed)).IsTrue();
    }

    [Test]
    public async Task DayThatPassed_IsNotAnswered()
    {
        var schedule = Working();

        var usual = schedule.Answer(
            LabourDay,
            plan: null,
            Loading.LeavesWhatThereIs,
            hasStops: false,
            isInService: true,
            At("2027-05-02 12:00")
        );

        await Assert.That(usual.Error).IsEqualTo(TimetableErrors.DatePassed);
    }

    private static Schedule Working()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(schedule.Plan(HoursOf(Day("09:00-23:00")), hasStops: false, isInService: true, EveryService, Noon));
        return schedule;
    }
}
