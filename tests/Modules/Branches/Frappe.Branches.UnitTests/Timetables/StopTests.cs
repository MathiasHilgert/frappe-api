using System.Text.Json;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Schedules.Events;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>Where a food truck goes. 10 February 2027 is a Wednesday, and it is noon there.</summary>
public sealed class StopTests
{
    private static readonly DateTimeOffset Noon = At("2027-02-10 12:00");
    private static readonly DateOnly Today = Date("2027-02-10");

    [Test]
    public async Task WeeklyStop_ThatWouldNeverGo_IsRefused()
    {
        await Assert.That(Weekly("2027-02-10", "2027-02-15", DayOfWeek.Tuesday).Error).IsEqualTo(StopErrors.Never);
        await Assert.That(Weekly("2027-02-10", "2027-02-09", DayOfWeek.Wednesday).Error).IsEqualTo(StopErrors.Never);
        await Assert.That(Weekly("2027-02-10", "2027-02-16", DayOfWeek.Tuesday).IsSuccess).IsTrue();
        await Assert.That(Weekly("2027-02-10", last: null, DayOfWeek.Tuesday).IsSuccess).IsTrue();
    }

    [Test]
    public async Task NextDay_IsTheFirstOneItGoes()
    {
        var weekly = WeeklyFrom(DayOfWeek.Tuesday, "2027-02-10", "2027-03-02", "12:00-15:00")
            .Cancelling(Date("2027-02-16"), isCancelled: true)
            .Cancelling(Date("2027-02-23"), isCancelled: true);
        var once = Once("2027-02-12", "12:00-15:00");

        await Assert.That(weekly.NextOn(Today)).IsEqualTo(Date("2027-03-02"));
        await Assert.That(weekly.NextOn(Date("2027-03-03"))).IsNull();
        await Assert.That(once.NextOn(Today)).IsEqualTo(Date("2027-02-12"));
        await Assert.That(once.NextOn(Date("2027-02-13"))).IsNull();
        await Assert
            .That(weekly.Cancelling(Date("2027-02-16"), isCancelled: false).NextOn(Today))
            .IsEqualTo(Date("2027-02-16"));
    }

    /// <summary>It is never in two places at once, on any day to come.</summary>
    [Test]
    [Arguments("12:00-15:00", "15:00-18:00", false)]
    [Arguments("12:00-15:00", "14:59-18:00", true)]
    [Arguments("20:00-02:00", "23:00-23:30", true)]
    [Arguments("20:00-02:00", "18:00-20:00", false)]
    public async Task StopsOfTheSameDay_DoNotOverlap(string one, string other, bool isRefused)
    {
        var truck = Truck();
        Must(Put(truck, WeeklyFrom(DayOfWeek.Tuesday, "2027-02-10", last: null, one)));

        var weekly = Put(truck, WeeklyFrom(DayOfWeek.Tuesday, "2027-06-01", last: null, other));
        var once = Put(truck, Once("2027-02-16", other));

        foreach (var loaded in new[] { weekly, once })
            await Assert.That(loaded.IsFailure ? loaded.Error : null).IsEqualTo(isRefused ? StopErrors.Overlaps : null);
    }

    [Test]
    public async Task StopsThatShareNoDay_MayBeAtTheSameTime()
    {
        var truck = Truck();
        Must(Put(truck, WeeklyFrom(DayOfWeek.Tuesday, "2027-02-10", "2027-03-02", "12:00-15:00")));

        Must(Put(truck, WeeklyFrom(DayOfWeek.Friday, "2027-02-10", last: null, "12:00-15:00")));
        Must(Put(truck, WeeklyFrom(DayOfWeek.Tuesday, "2027-03-03", last: null, "12:00-15:00")));
        Must(Put(truck, Once("2027-02-17", "12:00-15:00")));

        await Assert.That(Put(truck, Once("2027-02-23", "12:00-15:00")).Error).IsEqualTo(StopErrors.Overlaps);
        await Assert.That(truck.Stops.Count).IsEqualTo(4);
    }

    /// <summary>The day that is cancelled is free for another place, and then the first one does not come back to it.</summary>
    [Test]
    public async Task DayThatIsCancelled_IsFreeForAnotherStop()
    {
        var truck = Truck();
        var tuesdays = WeeklyFrom(DayOfWeek.Tuesday, "2027-02-10", last: null, "12:00-15:00");
        Must(Put(truck, tuesdays));

        Must(truck.Cancel(tuesdays.Id, Date("2027-02-16"), isCancelled: true, isInService: true, Noon));
        var party = Once("2027-02-16", "13:00-18:00");
        Must(Put(truck, party));
        var back = truck.Cancel(tuesdays.Id, Date("2027-02-16"), isCancelled: false, isInService: true, Noon);
        Must(truck.Unload(party.Id, isInService: true, Noon));
        Must(truck.Cancel(tuesdays.Id, Date("2027-02-16"), isCancelled: false, isInService: true, Noon));

        await Assert.That(back.Error).IsEqualTo(StopErrors.Overlaps);
        await Assert.That(truck.Stops.Single().Cancelled).IsEmpty();
    }

    [Test]
    [Arguments("2027-02-09", StopErrors.NotOnThatDayCode)]
    [Arguments("2027-02-17", StopErrors.NotOnThatDayCode)]
    [Arguments("2029-02-13", TimetableErrors.DateTooFarCode)]
    public async Task OnlyADayToComeOfTheStop_IsCancelled(string day, string code)
    {
        var truck = Truck();
        var tuesdays = WeeklyFrom(DayOfWeek.Tuesday, "2027-02-10", last: null, "12:00-15:00");
        var once = Once("2027-02-12", "12:00-15:00");
        Must(Put(truck, tuesdays));
        Must(Put(truck, once));

        await Assert.That(Cancel(tuesdays.Id, day).Error.Code).IsEqualTo(code);
        await Assert.That(Cancel(once.Id, "2027-02-12").Error).IsEqualTo(StopErrors.NotOnThatDay);
        await Assert.That(Cancel(StopId.New(), "2027-02-16").Error).IsEqualTo(StopErrors.NotFound);

        Result Cancel(StopId id, string which) =>
            truck.Cancel(id, Date(which), isCancelled: true, isInService: true, Noon);
    }

    /// <summary>It is said with the day it began. What passed stays as it was, and so do the days that somebody cancelled.</summary>
    [Test]
    public async Task StopThatBegan_ChangesFromNowOn_AndKeepsItsCancelledDays()
    {
        var truck = Truck();
        var tuesdays = WeeklyFrom(DayOfWeek.Tuesday, "2027-02-10", last: null, "12:00-15:00");
        Must(Put(truck, tuesdays));
        Must(truck.Cancel(tuesdays.Id, Date("2027-02-16"), isCancelled: true, isInService: true, Noon));
        Must(truck.Cancel(tuesdays.Id, Date("2027-03-02"), isCancelled: true, isInService: true, Noon));
        var later = At("2027-02-27 12:00");

        var moved = Put(truck, Same("2027-03-03", "19:00-23:00"), later);
        Must(Put(truck, Same("2027-02-10", "19:00-23:00"), later));

        await Assert.That(moved.Error).IsEqualTo(StopErrors.Passed);
        var going = truck.Stops.Single(stop => stop.Id == tuesdays.Id);
        var past = truck.Stops.Single(stop => stop.Id != tuesdays.Id);
        await Assert.That((going.Shift, going.FirstDay)).IsEqualTo((Shift("19:00-23:00"), Date("2027-02-27")));
        await Assert.That(going.Cancelled.Single()).IsEqualTo(Date("2027-03-02"));
        await Assert.That((past.Shift, past.LastDay)).IsEqualTo((Shift("12:00-15:00"), Date("2027-02-26")));
        await Assert.That(past.Cancelled.Single()).IsEqualTo(Date("2027-02-16"));

        Stop Same(string first, string shift) =>
            Stop.Weekly(tuesdays.Id, DayOfWeek.Tuesday, Date(first), lastDay: null, Shift(shift), Square).Value;
    }

    /// <summary>
    /// It is there until the night, and from now on it goes at an hour that passed: today stays as it was, and is never left with none.
    /// </summary>
    [Test]
    [Arguments("2027-02-09")]
    [Arguments("2027-02-16")]
    public async Task StopThatIsToday_AndGoesAtAnHourThatPassed_ChangesFromTomorrow(string first)
    {
        var truck = Truck();
        var tuesdays = WeeklyFrom(DayOfWeek.Tuesday, first, last: null, "17:00-23:30");
        Must(Put(truck, tuesdays, At($"{first} 12:00")));
        var evening = At("2027-02-16 20:52");
        var morning = Shift("10:00-12:00");

        Must(
            Put(truck, Stop.Weekly(tuesdays.Id, DayOfWeek.Tuesday, Date(first), null, morning, Square).Value, evening)
        );

        var going = truck.Stops.Single(stop => stop.Id == tuesdays.Id);
        var today = truck.Stops.Single(stop => stop.IsOn(Date("2027-02-16")));
        await Assert.That((today.Shift, today.LastDay)).IsEqualTo((Shift("17:00-23:30"), Date("2027-02-16")));
        await Assert.That((going.Shift, going.NextOn(going.FirstDay))).IsEqualTo((morning, Date("2027-02-23")));
        await Assert.That(truck.AsTimetable(hasStops: true).StopAt(evening)).IsEqualTo(today);
    }

    /// <summary>It could never be taken away: one that passed is not touched. A weekly one goes the next week.</summary>
    [Test]
    public async Task StopOfToday_AtAnHourThatPassed_IsNotLoaded()
    {
        var truck = Truck();
        var evening = At("2027-02-16 20:52");

        var single = Put(truck, Once("2027-02-16", "10:00-12:00"), evening);
        Must(Put(truck, Once("2027-02-16", "19:00-23:00"), evening));
        Must(Put(truck, WeeklyFrom(DayOfWeek.Tuesday, "2027-02-16", last: null, "10:00-12:00"), evening));

        await Assert.That(single.Error).IsEqualTo(StopErrors.Passed);
        await Assert.That(truck.Stops.Count).IsEqualTo(2);
    }

    [Test]
    public async Task StopThatIsDeleted_EndsYesterday_WhenItBegan()
    {
        var truck = Truck();
        var tuesdays = WeeklyFrom(DayOfWeek.Tuesday, "2027-02-10", last: null, "12:00-15:00");
        var once = Once("2027-02-12", "12:00-15:00");
        Must(Put(truck, tuesdays));
        Must(Put(truck, once));

        Must(truck.Unload(once.Id, isInService: true, Noon));
        Must(truck.Unload(once.Id, isInService: true, Noon));
        Must(truck.Unload(tuesdays.Id, isInService: true, At("2027-02-20 12:00")));

        await Assert.That(truck.Stops.Single().LastDay).IsEqualTo(Date("2027-02-19"));
        await Assert.That(truck.StopsAhead(At("2027-02-20 12:00"))).IsEmpty();
        await Assert
            .That(truck.Unload(tuesdays.Id, isInService: true, At("2027-02-21 12:00")).Error)
            .IsEqualTo(StopErrors.Passed);
    }

    [Test]
    [Arguments("2027-02-09", "12:00-15:00", StopErrors.PassedCode)]
    [Arguments("0001-01-01", "12:00-15:00", StopErrors.PassedCode)]
    [Arguments("9999-12-31", "22:00-02:00", TimetableErrors.DateTooFarCode)]
    [Arguments("2029-02-11", "12:00-15:00", TimetableErrors.DateTooFarCode)]
    [Arguments("2027-02-12", "22:00-06:00", TimetableErrors.PastDayEndCode)]
    [Arguments("2027-02-12", "03:00-06:00", TimetableErrors.PastDayEndCode)]
    public async Task StopThatCannotBe_IsRefused(string day, string shift, string code) =>
        await Assert.That(Put(Truck(), Once(day, shift)).Error.Code).IsEqualTo(code);

    [Test]
    public async Task OnlyAFoodTruck_HasStops()
    {
        var refused = Schedule
            .Of(BranchId.New(), BuenosAires, Noon)
            .Load(Once("2027-02-12", "12:00-15:00"), hasStops: false, isInService: true, Noon);

        await Assert.That(refused.Error).IsEqualTo(StopErrors.NotAFoodTruck);
    }

    [Test]
    public async Task Stops_HaveAMaximum_OfEachKind()
    {
        var truck = Truck();
        foreach (var index in Enumerable.Range(0, Schedule.MaxWeeklyStops))
            Must(Put(truck, WeeklyFrom((DayOfWeek)(index % 7), "2027-02-10", last: null, $"{8 + (index / 7)}:00")));

        await Assert
            .That(Put(truck, WeeklyFrom(DayOfWeek.Friday, "2027-02-10", last: null, "22:00-23:00")).Error)
            .IsEqualTo(StopErrors.TooMany);
        Must(Put(truck, Once("2027-02-12", "22:00-23:00")));

        static Stop WeeklyFrom(DayOfWeek day, string first, string? last, string shift) =>
            TimetableBuilder.WeeklyFrom(
                day,
                first,
                last,
                shift.Length > 5 ? shift : $"{Hour(shift)}:00-{Hour(shift)}:30"
            );

        static string Hour(string text) => text.Split(':')[0].PadLeft(2, '0');
    }

    /// <summary>It makes a stop of that day longer, or opens nothing.</summary>
    [Test]
    [Arguments("2027-02-10 14:00", "2027-02-10 16:00", true)]
    [Arguments("2027-02-10 15:00", "2027-02-10 16:00", true)]
    [Arguments("2027-02-10 15:01", "2027-02-10 16:00", false)]
    [Arguments("2027-02-10 11:00", "2027-02-10 12:00", true)]
    [Arguments("2027-02-10 10:00", "2027-02-10 11:59", false)]
    public async Task ExtraOpening_TouchesAStop(string from, string until, bool isTaken)
    {
        var truck = Truck();
        Must(Put(truck, Once("2027-02-10", "12:00-15:00"), At("2027-02-10 08:00")));

        var opened = truck.Change(Opened(from, until), hasStops: true, At(from));

        await Assert.That(opened.IsSuccess ? null : opened.Error).IsEqualTo(isTaken ? null : StopErrors.NeedsAPlace);
    }

    [Test]
    public async Task ExtraOpening_OnADayThatIsClosed_HasNoPlace()
    {
        var truck = Truck();
        Must(Put(truck, Once("2027-02-10", "12:00-15:00")));
        Must(truck.Load(ClosedOn("2027-02-10"), Loading.Replaces, hasStops: true, isInService: true, Noon));

        var opened = truck.Change(
            Opened("2027-02-10 13:00", "2027-02-10 16:00"),
            hasStops: true,
            At("2027-02-10 13:00")
        );

        await Assert.That(opened.Error).IsEqualTo(StopErrors.NeedsAPlace);
    }

    [Test]
    [Arguments("2027-02-10 13:00", "12:00-15:00")]
    [Arguments("2027-02-10 15:00", "15:00-17:00")]
    [Arguments("2027-02-10 17:30", "15:00-17:00")]
    public async Task PlaceItIsAt_IsTheOneOfThatHour_OrTheOneThatWasMadeLonger(string at, string shift)
    {
        var timetable = FoodTruck with
        {
            Stops =
            [
                Once("2027-02-10", "12:00-15:00"),
                Once("2027-02-10", "15:00-17:00"),
                Once("2027-02-11", "12:00-15:00"),
            ],
        };

        await Assert.That(timetable.StopAt(At(at))!.Shift).IsEqualTo(Shift(shift));
        await Assert.That(timetable.StopAt(At("2027-02-12 13:00"))).IsNull();
    }

    /// <summary>Only what closes it is still true of a food truck.</summary>
    [Test]
    public async Task BranchThatBecomesAFoodTruck_KeepsOnlyWhatClosesIt()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var hours = HoursOf(Day("09:00-23:00"));
        Must(schedule.Plan(hours, hasStops: false, isInService: true, EveryService, Noon));
        Must(schedule.PlanNext(new(hours, Date("2027-05-01")), hasStops: false, isInService: true, EveryService, Noon));
        foreach (var date in new[] { ClosedOn("2027-02-13"), On("2027-02-14", Day("10:00-12:00")) })
            Must(schedule.Load(date, Loading.Replaces, hasStops: false, isInService: true, Noon));
        var open = Period.Create(PeriodId.New(), Date("2027-04-01"), Date("2027-04-03"), hours).Value;
        foreach (var period in new[] { ClosedFrom("2027-03-01", "2027-03-05"), open })
            Must(schedule.Load(period, Loading.LeavesWhatThereIs, hasStops: false, isInService: true, Noon));
        Must(schedule.Change(Opened("2027-02-10 12:00", "2027-02-10 23:30"), hasStops: false, Noon));

        var first = Once("2027-02-12", "12:00-15:00");
        Must(schedule.GoTo(first, isInService: true, Noon));

        await Assert.That((schedule.Hours, schedule.NextHours, schedule.NextHoursFrom)).IsEqualTo((null, null, null));
        await Assert.That(schedule.Dates.Single().Day).IsEqualTo(Date("2027-02-13"));
        await Assert.That(schedule.Periods.Single().FirstDay).IsEqualTo(Date("2027-03-01"));
        await Assert.That(schedule.Live.Single().EndedAt).IsNotNull();
        await Assert.That(schedule.Events().OfType<ScheduleChanged>().Last().Schedule.Stops.Single()).IsEqualTo(first);
    }

    /// <summary>The ones it still goes to are given up. Where it was stays written.</summary>
    [Test]
    public async Task FoodTruckThatStaysSomewhere_GivesUpItsStopsAhead_AndKeepsTheOnesThatPassed()
    {
        var truck = Truck();
        Must(Put(truck, Once("2027-01-20", "12:00-15:00"), At("2027-01-19 12:00")));
        Must(
            Put(truck, WeeklyFrom(DayOfWeek.Tuesday, "2027-01-26", last: null, "12:00-15:00"), At("2027-01-19 12:00"))
        );
        Must(Put(truck, Once("2027-02-10", "16:00-18:00")));
        Must(Put(truck, Once("2027-02-12", "12:00-15:00")));
        Must(Put(truck, WeeklyFrom(DayOfWeek.Friday, "2027-02-19", last: null, "12:00-15:00")));
        var cordoba = LocalZone.Create("America/Argentina/Cordoba").Value;
        var hours = HoursOf(Day("09:00-13:00"));

        Must(truck.StayAt(hours, cordoba, hasWorked: true, isInService: true, EveryService, Noon));

        await Assert
            .That(string.Join(", ", truck.Stops.Select(stop => $"{stop.FirstDay:MM-dd} to {stop.LastDay:MM-dd}")))
            .IsEqualTo("01-20 to 01-20, 01-26 to 02-09");
        await Assert.That(truck.StopsAhead(Noon)).IsEmpty();
        await Assert.That((truck.Hours, truck.Zone)).IsEqualTo((hours, cordoba));
        await Assert.That(truck.AsTimetable(hasStops: false).ZoneOf(Today)).IsEqualTo(BuenosAires);
    }

    [Test]
    public async Task FoodTruckInService_DoesNotStayWhereItNeverOpens()
    {
        var closed = Truck()
            .StayAt(HoursOf(DayHours.Closed), BuenosAires, hasWorked: true, isInService: true, EveryService, Noon);

        await Assert.That(closed.Error).IsEqualTo(BranchErrors.RequiredInService);
    }

    /// <summary>One that never worked has no day behind to respect: its clock is the one of its city since ever.</summary>
    [Test]
    public async Task FoodTruckThatNeverWorked_TakesTheClockOfItsCityAtOnce()
    {
        var truck = Truck();
        var newYork = TimetableBuilder.NewYork;

        Must(
            truck.StayAt(HoursOf(Day("09:00-13:00")), newYork, hasWorked: false, isInService: false, EveryService, Noon)
        );

        await Assert.That(truck.AsTimetable(hasStops: false).ZoneOf(Today)).IsEqualTo(newYork);
    }

    /// <summary>What ended at three is not ahead at eight, though it is still that day.</summary>
    [Test]
    [Arguments("2027-02-10 14:59", 1)]
    [Arguments("2027-02-10 15:00", 0)]
    public async Task StopThatIsOver_IsNotAhead(string at, int ahead)
    {
        var truck = Truck();
        Must(Put(truck, Once("2027-02-10", "12:00-15:00")));

        await Assert.That(truck.StopsAhead(At(at)).Count).IsEqualTo(ahead);
    }

    [Test]
    public async Task WeeklyStopThatIsOverToday_IsStillAhead()
    {
        var truck = Truck();
        Must(Put(truck, WeeklyFrom(DayOfWeek.Wednesday, "2027-02-10", "2027-02-10", "12:00-15:00")));
        var last = truck.StopsAhead(At("2027-02-10 20:00")).Count;
        Must(Put(truck, WeeklyFrom(DayOfWeek.Wednesday, "2027-02-11", last: null, "12:00-15:00")));

        await Assert.That((last, truck.StopsAhead(At("2027-02-10 20:00")).Count)).IsEqualTo((0, 1));
    }

    [Test]
    public async Task StopAtTheEndOfTheCalendar_NeverGoes()
    {
        var end = DateOnly.MaxValue;

        await Assert
            .That(Stop.Weekly(StopId.New(), DayOfWeek.Monday, end, lastDay: null, Shift("12:00-15:00"), Square).Error)
            .IsEqualTo(StopErrors.Never);
        await Assert.That(new DaySpan(end, Last: null).Has(end.DayOfWeek)).IsTrue();
    }

    [Test]
    public async Task DaysThatWereCancelled_AreShownFromTodayOn()
    {
        var stop = TimetableBuilder.Weekly(DayOfWeek.Tuesday, "12:00-15:00", "2027-02-02", "2027-02-16");
        Dictionary<string, string> names = new(StringComparer.Ordinal) { ["AR-02000010"] = "Buenos Aires" };

        var shown = ShownStop.Of(stop, Today, names);

        await Assert.That(shown.Repeats!.Cancelled.Single()).IsEqualTo(Date("2027-02-16"));
    }

    /// <summary>Others hear when it opens and in which city, and never where.</summary>
    [Test]
    public async Task WhatOthersHear_OfAStop_IsItsHoursAndItsCity()
    {
        var truck = Truck();
        var hidden = new StopSpot(Square.Locality, Square.Place, IsPublic: false);
        var tuesdays = Stop.Weekly(
            StopId.New(),
            DayOfWeek.Tuesday,
            Today,
            lastDay: null,
            Shift("20:00-02:00"),
            hidden
        ).Value;
        Must(Put(truck, tuesdays));
        Must(Put(truck, Once("2027-02-12", "12:00-15:00")));
        Must(truck.Cancel(tuesdays.Id, Date("2027-02-16"), isCancelled: true, isInService: true, Noon));

        var told = truck.Events().OfType<ScheduleChanged>().Last();
        var stops = new ScheduleChangedPublisher().Map(told).Schedule.Stops;

        await Assert.That(stops.Count).IsEqualTo(2);
        await Assert
            .That((stops[0].Weekday, stops[0].FirstDay, stops[0].IsPublic))
            .IsEqualTo((null, Date("2027-02-12"), true));
        await Assert.That((stops[1].Weekday, stops[1].LastDay, stops[1].IsPublic)).IsEqualTo(("tuesday", null, false));
        await Assert.That(stops[1].Cancelled.Single()).IsEqualTo(Date("2027-02-16"));
        await Assert.That((stops[1].Hours.From, stops[1].Hours.To)).IsEqualTo((new(20, 0), new(2, 0)));
        await Assert.That(stops[1].Locality).IsEqualTo("AR-02000010");
        await Assert.That(JsonSerializer.Serialize(stops)).DoesNotContain("Serrano");
    }

    [Test]
    public async Task Place_IsKeptInOneText_AndNeverPrinted()
    {
        var whole = StopPlace.Of("Plaza Serrano", "Serrano 1500", MapPoint.Create(-34.5885, -58.4304).Value);
        var least = StopPlace.Of("Plaza Serrano", street: null, point: null);

        await Assert.That(StopPlace.FromStorage(whole.Value)).IsEqualTo(whole);
        await Assert.That(StopPlace.FromStorage(least.Value)).IsEqualTo(least);
        await Assert.That($"{whole}").DoesNotContain("Serrano");
        await Assert.That(() => StopPlace.FromStorage("2\nPlaza\n\n\n")).Throws<FormatException>();
        await Assert.That(() => StopPlace.FromStorage("1\nPlaza")).Throws<FormatException>();
    }

    private static Result<Stop> Weekly(string first, string? last, DayOfWeek weekday) =>
        Stop.Weekly(StopId.New(), weekday, Date(first), last is null ? null : Date(last), Shift("12:00-15:00"), Square);

    private static Schedule Truck() => Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));

    private static Result Put(Schedule truck, Stop stop, DateTimeOffset? now = null) =>
        truck.Load(stop, hasStops: true, isInService: true, now ?? Noon);
}
