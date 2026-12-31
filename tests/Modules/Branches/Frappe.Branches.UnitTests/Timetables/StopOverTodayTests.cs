using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>
/// A stop from twelve to three, given up at eight in the evening of the same day: the food truck was there, so it stays written. 10
/// February 2027 is a Wednesday.
/// </summary>
public sealed class StopOverTodayTests
{
    private static readonly DateTimeOffset Evening = At("2027-02-10 20:00");
    private static readonly DateOnly Today = Date("2027-02-10");

    [Test]
    [Arguments("2027-02-10", null)]
    [Arguments("2027-02-10", "2027-02-24")]
    [Arguments("2027-01-27", null)]
    [Arguments("2027-01-27", "2027-02-10")]
    public async Task WeeklyStop_KeepsTheVisitOfToday_WhenItsTruckStaysSomewhere(string first, string? last)
    {
        var truck = TruckWith(WeeklyFrom(DayOfWeek.Wednesday, first, last, "12:00-15:00"), first);

        Must(
            truck.StayAt(
                HoursOf(Day("09:00-13:00")),
                BuenosAires,
                hasWorked: true,
                isInService: true,
                EveryService,
                Evening
            )
        );

        await AssertWasThereTodayAsync(truck);
    }

    [Test]
    [Arguments("2027-02-10", null)]
    [Arguments("2027-02-10", "2027-02-24")]
    [Arguments("2027-01-27", null)]
    [Arguments("2027-01-27", "2027-02-10")]
    public async Task WeeklyStop_KeepsTheVisitOfToday_WhenItIsTakenAway(string first, string? last)
    {
        var stop = WeeklyFrom(DayOfWeek.Wednesday, first, last, "12:00-15:00");
        var truck = TruckWith(stop, first);

        var taken = truck.Unload(stop.Id, isInService: true, Evening);

        // One with no day left may be refused, as any that passed. Either way it was there.
        await Assert.That(taken.IsSuccess || taken.Error == StopErrors.Passed).IsTrue();
        await AssertWasThereTodayAsync(truck);
    }

    /// <summary>One with no day left has nothing to take away, as any that passed.</summary>
    [Test]
    public async Task StopThatIsOver_WithNoDayLeft_IsNotTakenAway()
    {
        var once = Once("2027-02-10", "12:00-15:00");
        var truck = TruckWith(once, "2027-02-10");
        var weekly = WeeklyFrom(DayOfWeek.Wednesday, "2027-01-27", "2027-02-10", "12:00-15:00");
        var last = TruckWith(weekly, "2027-01-27");

        await Assert.That(truck.Unload(once.Id, isInService: true, Evening).Error).IsEqualTo(StopErrors.Passed);
        await Assert.That(last.Unload(weekly.Id, isInService: true, Evening).Error).IsEqualTo(StopErrors.Passed);
        await AssertWasThereTodayAsync(truck);
        await AssertWasThereTodayAsync(last);
    }

    /// <summary>It was there at noon, so it is not said in the evening that it goes at nine. The same again changes nothing.</summary>
    [Test]
    public async Task StopThatIsOver_IsNotSaidAgain_InAnotherWay()
    {
        var once = Once("2027-02-10", "12:00-15:00");
        var truck = TruckWith(once, "2027-02-10");
        var later = Stop.Once(once.Id, Today, Shift("21:00-23:00"), Square);
        var tomorrow = Stop.Once(once.Id, Today.AddDays(1), Shift("12:00-15:00"), Square);

        var changed = truck.Load(later, hasStops: true, isInService: true, Evening);
        var moved = truck.Load(tomorrow, hasStops: true, isInService: true, Evening);
        Must(truck.Load(once, hasStops: true, isInService: true, Evening));
        Must(truck.Load(Once("2027-02-10", "21:00-23:00"), hasStops: true, isInService: true, Evening));

        await Assert.That((changed.Error, moved.Error)).IsEqualTo((StopErrors.Passed, StopErrors.Passed));
        await Assert.That(truck.Stops.Single(stop => stop.Id == once.Id)).IsEqualTo(once);
    }

    /// <summary>
    /// A weekly one that is said in another way is so from its next day on: where it was before stays written, today too once it left.
    /// </summary>
    [Test]
    [Arguments("2027-01-27", DayOfWeek.Wednesday, "21:00-23:00", "20:00", "2027-01-27 2027-02-10")]
    [Arguments("2027-01-27", DayOfWeek.Wednesday, "21:00-23:00", "08:00", "2027-01-27 2027-02-09")]
    [Arguments("2027-01-27", DayOfWeek.Thursday, "12:00-15:00", "20:00", "2027-01-27 2027-02-10")]
    [Arguments("2027-02-10", DayOfWeek.Wednesday, "21:00-23:00", "20:00", "2027-02-10 2027-02-10")]
    [Arguments("2027-02-10", DayOfWeek.Wednesday, "21:00-23:00", "08:00", null)]
    [Arguments("2027-02-04", DayOfWeek.Wednesday, "21:00-23:00", "08:00", null)]
    public async Task WeeklyStop_ChangesFromItsNextDayOn(
        string first,
        DayOfWeek weekday,
        string shift,
        string hour,
        string? expectedPast
    )
    {
        var stop = WeeklyFrom(DayOfWeek.Wednesday, first, null, "12:00-15:00");
        var truck = TruckWith(stop, first);
        var said = Stop.Weekly(stop.Id, weekday, stop.FirstDay, lastDay: null, Shift(shift), Square).Value;

        Must(truck.Load(said, hasStops: true, isInService: true, At($"2027-02-10 {hour}")));

        var going = truck.Stops.Single(one => one.Id == stop.Id);
        var past = truck.Stops.SingleOrDefault(one => one.Id != stop.Id);
        await Assert.That((going.Weekday, going.Shift)).IsEqualTo((weekday, Shift(shift)));
        await Assert
            .That(past is null ? null : $"{past.FirstDay:yyyy-MM-dd} {past.LastDay:yyyy-MM-dd}")
            .IsEqualTo(expectedPast);
        if (past is not null)
            await Assert.That((past.Shift, going.FirstDay)).IsEqualTo((stop.Shift, past.LastDay!.Value.AddDays(1)));
    }

    /// <summary>Whoever hides a place hides it all: it may be a home, and it was one last week too.</summary>
    [Test]
    public async Task PlaceThatIsHidden_IsHiddenWhereItWasToo()
    {
        var stop = WeeklyFrom(DayOfWeek.Wednesday, "2027-01-27", null, "12:00-15:00");
        var truck = TruckWith(stop, "2027-01-27");
        var hidden = Stop.Weekly(
            stop.Id,
            DayOfWeek.Wednesday,
            stop.FirstDay,
            lastDay: null,
            stop.Shift,
            Square with
            {
                IsPublic = false,
            }
        ).Value;

        Must(truck.Load(hidden, hasStops: true, isInService: true, Evening));

        await Assert.That(truck.Stops.Any(one => one.IsPublic)).IsFalse();
        await Assert.That(truck.Stops.Any(one => one.IsOn(Today))).IsTrue();
    }

    /// <summary>Its hours changed first, so where it was is written apart by then.</summary>
    [Test]
    public async Task PlaceThatIsHidden_IsHiddenInEveryPieceOfBefore()
    {
        var stop = WeeklyFrom(DayOfWeek.Wednesday, "2027-01-27", null, "12:00-15:00");
        var truck = TruckWith(stop, "2027-01-27");
        Stop Said(string shift, bool isPublic) =>
            Stop.Weekly(
                stop.Id,
                DayOfWeek.Wednesday,
                truck.Stops.Single(one => one.Id == stop.Id).FirstDay,
                lastDay: null,
                Shift(shift),
                Square with
                {
                    IsPublic = isPublic,
                }
            ).Value;
        Must(truck.Load(Said("13:00-16:00", isPublic: true), hasStops: true, isInService: true, Evening));

        Must(truck.Load(Said("13:00-16:00", isPublic: false), hasStops: true, isInService: true, Evening));

        await Assert.That(truck.Stops.Count).IsEqualTo(2);
        await Assert.That(truck.Stops.Any(one => one.IsPublic)).IsFalse();
    }

    /// <summary>Hidden and without its street at once: the piece of before still has the street.</summary>
    [Test]
    public async Task PlaceThatIsHidden_AndCorrectedAtOnce_IsHiddenAsItWasToo()
    {
        var stop = WeeklyFrom(DayOfWeek.Wednesday, "2027-01-27", null, "12:00-15:00");
        var truck = TruckWith(stop, "2027-01-27");
        var corrected = new StopSpot(
            Square.Locality,
            StopPlace.Of("Plaza", street: null, point: null),
            IsPublic: false
        );
        var said = Stop.Weekly(stop.Id, DayOfWeek.Wednesday, stop.FirstDay, null, stop.Shift, corrected);

        Must(truck.Load(said.Value, hasStops: true, isInService: true, Evening));

        await Assert.That(truck.Stops.Count).IsEqualTo(2);
        await Assert.That(truck.Stops.Any(one => one.IsPublic)).IsFalse();
    }

    /// <summary>Another stop was at the same home, and somebody took it away before.</summary>
    [Test]
    public async Task PlaceThatIsHidden_IsHiddenForAStopThatEndedThere()
    {
        var stop = WeeklyFrom(DayOfWeek.Wednesday, "2027-01-20", null, "12:00-15:00");
        var truck = TruckWith(stop, "2027-01-20");
        var mondays = WeeklyFrom(DayOfWeek.Monday, "2027-01-25", null, "12:00-15:00");
        Must(truck.Load(mondays, hasStops: true, isInService: true, At("2027-01-20 08:00")));
        Must(truck.Unload(mondays.Id, isInService: true, At("2027-02-03 08:00")));
        var hidden = Stop.Weekly(
            stop.Id,
            DayOfWeek.Wednesday,
            stop.FirstDay,
            null,
            stop.Shift,
            Square with
            {
                IsPublic = false,
            }
        );

        Must(truck.Load(hidden.Value, hasStops: true, isInService: true, Evening));

        await Assert.That(truck.Stops.Any(one => one.IsPublic)).IsFalse();
    }

    /// <summary>It is over, and nothing else of it changes: whoever finds out that it was a home hides it all the same.</summary>
    [Test]
    public async Task StopThatIsOver_IsHidden()
    {
        var once = Once("2027-02-10", "12:00-15:00");
        var truck = TruckWith(once, "2027-02-10");
        var hidden = Stop.Once(once.Id, Today, once.Shift, Square with { IsPublic = false });
        var moved = Stop.Once(once.Id, Today, Shift("21:00-23:00"), Square with { IsPublic = false });

        var refused = truck.Load(moved, hasStops: true, isInService: true, Evening);
        Must(truck.Load(hidden, hasStops: true, isInService: true, Evening));

        await Assert.That(refused.Error).IsEqualTo(StopErrors.Passed);
        await Assert.That(truck.Stops.Single()).IsEqualTo(hidden);
    }

    /// <summary>It went on Tuesdays. Said in the evening to go on Wednesdays at noon, it was not there today.</summary>
    [Test]
    [Arguments(DayOfWeek.Tuesday, "12:00-15:00")]
    [Arguments(DayOfWeek.Wednesday, "22:00-23:00")]
    public async Task WeeklyStop_IsNotSaidToHaveGoneToday(DayOfWeek weekday, string shift)
    {
        var stop = WeeklyFrom(weekday, "2027-01-27", null, shift);
        var truck = TruckWith(stop, "2027-01-27");
        var said = Stop.Weekly(stop.Id, DayOfWeek.Wednesday, stop.FirstDay, null, Shift("12:00-15:00"), Square).Value;

        Must(truck.Load(said, hasStops: true, isInService: true, Evening));

        await Assert.That(truck.Stops.Any(one => one.IsOn(Today))).IsFalse();
        await Assert.That(truck.Stops.Single(one => one.Id == stop.Id).NextOn(Today)).IsEqualTo(Date("2027-02-17"));
    }

    /// <summary>A day that is cancelled may come back, so its stop keeps its place among the twenty.</summary>
    [Test]
    public async Task StopWhoseDaysAreCancelled_KeepsItsPlace()
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var morning = At("2027-02-09 08:00");
        for (var index = 0; index < Schedule.MaxWeeklyStops; index++)
        {
            var stop = WeeklyFrom(DayOfWeek.Wednesday, "2027-02-10", "2027-02-10", $"06:{index:00}-06:{index + 1:00}");
            Must(truck.Load(stop, hasStops: true, isInService: true, morning));
            Must(truck.Cancel(stop.Id, Today, isCancelled: true, isInService: true, morning));
        }

        var another = truck.Load(
            WeeklyFrom(DayOfWeek.Friday, "2027-02-10", null, "12:00-15:00"),
            hasStops: true,
            isInService: true,
            morning
        );

        await Assert.That(another.Error).IsEqualTo(StopErrors.TooMany);
    }

    /// <summary>It never went, and one of its days was cancelled before.</summary>
    [Test]
    public async Task WeeklyStopThatNeverWent_KeepsNoCancelledDayOfBefore()
    {
        var fridays = WeeklyFrom(DayOfWeek.Friday, "2027-02-01", null, "12:00-15:00");
        var truck = TruckWith(fridays, "2027-02-01");
        Must(
            truck.Cancel(fridays.Id, Date("2027-02-05"), isCancelled: true, isInService: true, At("2027-02-01 08:00"))
        );
        var said = Stop.Weekly(
            fridays.Id,
            DayOfWeek.Friday,
            fridays.FirstDay,
            null,
            Shift("19:00-21:00"),
            Square
        ).Value;

        Must(truck.Load(said, hasStops: true, isInService: true, Evening));

        await Assert.That(truck.Stops.Single().Cancelled).IsEmpty();
    }

    /// <summary>It hides its own place, and not the one of another stop that ended.</summary>
    [Test]
    public async Task PlaceThatIsHidden_LeavesTheOthers()
    {
        var stop = WeeklyFrom(DayOfWeek.Wednesday, "2027-01-27", null, "12:00-15:00");
        var truck = TruckWith(stop, "2027-01-27");
        var elsewhere = Square with { Place = StopPlace.Of("Parque Centenario", street: null, point: null) };
        var ended = Stop.Weekly(
            StopId.New(),
            DayOfWeek.Monday,
            Date("2027-01-27"),
            Date("2027-02-01"),
            Shift("12:00-15:00"),
            elsewhere
        );
        Must(truck.Load(ended.Value, hasStops: true, isInService: true, At("2027-01-27 08:00")));
        var hidden = Stop.Weekly(
            stop.Id,
            DayOfWeek.Wednesday,
            stop.FirstDay,
            null,
            stop.Shift,
            Square with
            {
                IsPublic = false,
            }
        );

        Must(truck.Load(hidden.Value, hasStops: true, isInService: true, Evening));

        await Assert.That(truck.Stops.Single(one => one.IsPublic).Id).IsEqualTo(ended.Value.Id);
    }

    /// <summary>What is written of before goes nowhere any more, so it takes nobody's place.</summary>
    [Test]
    public async Task TruckWithEveryStopItMayHave_ChangesThemAll()
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Stop[] stops =
        [
            .. Enumerable
                .Range(0, Schedule.MaxWeeklyStops)
                .Select(index =>
                    WeeklyFrom(DayOfWeek.Wednesday, "2027-02-10", null, $"06:{index:00}-06:{index + 1:00}")
                ),
        ];
        foreach (var stop in stops)
            Must(truck.Load(stop, hasStops: true, isInService: true, At("2027-02-09 08:00")));

        foreach (var (index, stop) in stops.Index())
        {
            var said = Stop.Weekly(
                stop.Id,
                DayOfWeek.Wednesday,
                stop.FirstDay,
                null,
                Shift($"07:{index:00}-07:{index + 1:00}"),
                Square
            );
            Must(truck.Load(said.Value, hasStops: true, isInService: true, Evening));
        }

        await Assert.That(truck.StopsAhead(Evening)).Count().IsEqualTo(Schedule.MaxWeeklyStops);
    }

    /// <summary>It began on Monday to go on Fridays. Said on Wednesday to go on Tuesdays, it was not there the day before.</summary>
    [Test]
    [Arguments(DayOfWeek.Tuesday, "12:00-15:00", "2027-02-11")]
    [Arguments(DayOfWeek.Wednesday, "12:00-15:00", "2027-02-11")]
    [Arguments(DayOfWeek.Wednesday, "21:00-23:00", "2027-02-10")]
    public async Task WeeklyStopThatNeverWent_IsNotSaidToHaveGone(DayOfWeek weekday, string shift, string expected)
    {
        var fridays = WeeklyFrom(DayOfWeek.Friday, "2027-02-08", null, "12:00-15:00");
        var truck = TruckWith(fridays, "2027-02-08");
        var said = Stop.Weekly(fridays.Id, weekday, fridays.FirstDay, lastDay: null, Shift(shift), Square).Value;

        Must(truck.Load(said, hasStops: true, isInService: true, Evening));

        await Assert.That(truck.Stops.Single().FirstDay).IsEqualTo(Date(expected));
    }

    [Test]
    public async Task WeeklyStopWithNoDayLeft_StaysAsItWas()
    {
        var stop = WeeklyFrom(DayOfWeek.Wednesday, "2027-01-27", "2027-02-10", "12:00-15:00");
        var truck = TruckWith(stop, "2027-01-27");
        var said = Stop.Weekly(stop.Id, DayOfWeek.Wednesday, stop.FirstDay, Today, Shift("21:00-23:00"), Square).Value;

        var refused = truck.Load(said, hasStops: true, isInService: true, Evening);

        await Assert.That(refused.Error).IsEqualTo(StopErrors.Passed);
        await Assert.That(truck.Stops.Single()).IsEqualTo(stop);
    }

    /// <summary>One that only ends another day is the same one.</summary>
    [Test]
    public async Task WeeklyStop_ThatOnlyEndsAnotherDay_IsOne()
    {
        var stop = WeeklyFrom(DayOfWeek.Wednesday, "2027-01-27", null, "12:00-15:00");
        var truck = TruckWith(stop, "2027-01-27");
        var ending = Stop.Weekly(
            stop.Id,
            DayOfWeek.Wednesday,
            stop.FirstDay,
            Date("2027-03-03"),
            stop.Shift,
            Square
        ).Value;

        Must(truck.Load(ending, hasStops: true, isInService: true, Evening));

        await Assert.That(truck.Stops.Single()).IsEqualTo(ending);
    }

    /// <summary>It was there at noon: nobody can say in the evening that it was not, nor that it was when it did not go.</summary>
    [Test]
    public async Task VisitOfToday_IsNotCancelled_NorBroughtBack_OnceItIsOver()
    {
        var stop = WeeklyFrom(DayOfWeek.Wednesday, "2027-01-27", null, "12:00-15:00");
        var truck = TruckWith(stop, "2027-01-27");
        var never = TruckWith(stop, "2027-01-27");
        Must(never.Cancel(stop.Id, Today, isCancelled: true, isInService: true, At("2027-02-10 08:00")));

        var late = truck.Cancel(stop.Id, Today, isCancelled: true, isInService: true, Evening);
        var back = never.Cancel(stop.Id, Today, isCancelled: false, isInService: true, Evening);
        Must(truck.Cancel(stop.Id, Today.AddDays(7), isCancelled: true, isInService: true, Evening));

        await Assert.That((late.Error, back.Error)).IsEqualTo((StopErrors.Passed, StopErrors.Passed));
        await Assert
            .That((truck.Stops.Single().IsOn(Today), never.Stops.Single().IsOn(Today)))
            .IsEqualTo((true, false));
    }

    private static async Task AssertWasThereTodayAsync(Schedule truck)
    {
        var kept = truck.Stops.SingleOrDefault();
        await Assert.That(kept).IsNotNull();
        await Assert.That(kept!.LastDay!.Value).IsGreaterThanOrEqualTo(kept.FirstDay);
        await Assert.That(kept.IsOn(Today)).IsTrue();
        await Assert.That(truck.StopsAhead(Evening)).IsEmpty();
    }

    /// <summary>One with this stop, loaded the morning of its first day.</summary>
    private static Schedule TruckWith(Stop stop, string first)
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(truck.Load(stop, hasStops: true, isInService: true, At($"{first} 08:00")));
        return truck;
    }
}
