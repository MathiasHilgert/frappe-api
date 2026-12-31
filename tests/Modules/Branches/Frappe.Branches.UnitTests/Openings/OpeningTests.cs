using System.Globalization;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Openings;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Openings;

/// <summary>Which layer decides, and what is said of it. 29 December 2026 is a Tuesday.</summary>
public sealed class OpeningTests
{
    [Test]
    [Arguments("2026-12-29 08:59", "closed, opens 12-29 09:00 (Week)")]
    [Arguments("2026-12-29 09:00", "open until 12-29 13:00, orders until 12-29 12:30 (Week)")]
    [Arguments("2026-12-29 12:29", "open until 12-29 13:00, orders until 12-29 12:30 (Week)")]
    [Arguments("2026-12-29 12:30", "open until 12-29 13:00, no orders since 12-29 12:30 (Week)")]
    [Arguments("2026-12-29 13:00", "closed, opens 12-29 19:00 (Week)")]
    [Arguments("2026-12-29 20:20", "open until 12-30 01:00, orders until 12-30 00:30 (Week)")]
    [Arguments("2026-12-30 00:40", "open until 12-30 01:00, no orders since 12-30 00:30 (Week)")]
    [Arguments("2026-12-30 01:30", "closed, opens 12-30 09:00 (Week)")]
    public async Task NormalWeek_SaysUntilWhen(string at, string expected) =>
        await Assert.That(Palermo.Ask(at).Branch.Say()).IsEqualTo(expected);

    [Test]
    [Arguments("2026-12-30 00:40", "2026-12-29")]
    [Arguments("2026-12-30 04:59", "2026-12-29")]
    [Arguments("2026-12-30 05:00", "2026-12-30")]
    [Arguments("2026-12-30 23:59", "2026-12-30")]
    public async Task SmallHours_AreOfTheDayBefore(string at, string day) =>
        await Assert.That(Palermo.Ask(at).BusinessDay).IsEqualTo(Date(day));

    [Test]
    public async Task WayOfServing_FollowsTheBranch_OrItsOwnHours()
    {
        var services = Palermo.Ask("2026-12-30 01:30").Services;

        await Assert.That(services[Service.Pickup].Say()).IsEqualTo("closed, opens 12-30 09:00 (Week)");
        await Assert
            .That(services[Service.Delivery].Say())
            .IsEqualTo("open until 12-30 02:00, no orders since 12-30 01:30 (Week)");
    }

    [Test]
    public async Task WayOfServing_MayHaveOnlyItsOwnLastOrder()
    {
        var timetable = Of(HoursOf(Day("19:00-01:00"), deliveryLastOrder: 60));
        var asked = timetable.Ask("2026-12-30 00:15");

        await Assert.That(asked.Branch.Say()).IsEqualTo("open until 12-30 01:00, orders until 12-30 00:30 (Week)");
        await Assert
            .That(asked.Services[Service.Delivery].Say())
            .IsEqualTo("open until 12-30 01:00, no orders since 12-30 00:00 (Week)");
    }

    [Test]
    public async Task ShiftsThatTouch_AreOne()
    {
        var timetable = Of(HoursOf(Day("09:00-13:00", "13:00-17:00")));

        await Assert
            .That(timetable.Ask("2026-12-29 12:45").Branch.Say())
            .IsEqualTo("open until 12-29 17:00, orders until 12-29 16:30 (Week)");
    }

    [Test]
    public async Task AllDayEveryDay_NeverCloses()
    {
        var asked = Of(HoursOf(DayHours.AllDay)).Ask("2026-12-30 04:45").Branch;

        await Assert.That(asked.Say()).IsEqualTo("open, never closes (Week)");
        await Assert.That(asked.AcceptsOrders).IsTrue();
        await Assert.That(asked.OrdersUntil).IsNull();
    }

    [Test]
    public async Task AllDay_GoesFromTheEndOfTheDayBefore_ToItsOwn()
    {
        var timetable = Of(HoursOf(Day("09:00-13:00"))) with { Dates = Dates(On("2026-12-29", DayHours.AllDay)) };

        await Assert.That(timetable.Ask("2026-12-29 04:59").Branch.Say()).IsEqualTo("closed, opens 12-29 05:00 (Week)");
        await Assert
            .That(timetable.Ask("2026-12-29 05:00").Branch.Say())
            .IsEqualTo("open until 12-30 05:00, orders until 12-30 04:30 (Date)");
    }

    [Test]
    public async Task BusinessThatDoesNotWork_ClosesEverything_AndNobodyKnowsUntilWhen()
    {
        var timetable = Palermo with { Live = [Opened("2026-12-29 10:00", "2026-12-29 23:00")] };
        var asked = Opening.At(isBusinessActive: false, InService, EveryService, timetable, At("2026-12-29 12:00"));

        await Assert.That(asked.Branch.Say()).IsEqualTo("closed (Business)");
        await Assert
            .That(asked.Services.Values.Select(service => service.Say()))
            .IsEquivalentTo(Enumerable.Repeat("closed (Business)", 3));
    }

    [Test]
    public async Task BranchInPreparation_OrClosedForGood_IsClosedByItsLife()
    {
        var launched = InService.LaunchedAt;

        await Assert
            .That(Palermo.Ask("2026-12-29 12:00", new(null, null, null)).Branch.Say())
            .IsEqualTo("closed (Life)");
        await Assert
            .That(Palermo.Ask("2026-12-29 12:00", new(launched, null, launched)).Branch.Say())
            .IsEqualTo("closed (Life)");
    }

    [Test]
    public async Task LastDay_CountsWithItsSmallHours_AndNothingOpensItAfter()
    {
        var life = InService with { LastDay = Date("2027-03-31") };
        var timetable = Palermo with { Live = [Opened("2027-04-01 10:00", "2027-04-01 14:00")] };

        await Assert
            .That(timetable.Ask("2027-04-01 00:20", life).Branch.Say())
            .IsEqualTo("open until 04-01 01:00, orders until 04-01 00:30 (Week)");
        await Assert.That(timetable.Ask("2027-04-01 01:00", life).Branch.Say()).IsEqualTo("closed (Week)");
        await Assert.That(timetable.Ask("2027-04-01 12:00", life).Branch.Say()).IsEqualTo("closed (Life)");
    }

    [Test]
    public async Task LastDay_OfWhatNeverCloses_IsWhenItCloses()
    {
        var life = InService with { LastDay = Date("2027-03-31") };
        var timetable = Of(HoursOf(DayHours.AllDay));

        await Assert
            .That(timetable.Ask("2026-12-29 12:00", life).Branch.Say())
            .IsEqualTo("open until 04-01 05:00, orders until 04-01 04:30 (Week)");
    }

    [Test]
    public async Task WayOfServingThatIsNotOffered_IsClosed_AlsoWhenEverythingWasOpened()
    {
        var timetable = Palermo with { Live = [Opened("2026-12-29 14:00", "2026-12-29 16:00")] };
        var offers = new HashSet<Service> { Service.EatIn };
        var asked = Opening.At(isBusinessActive: true, InService, offers, timetable, At("2026-12-29 15:00"));

        await Assert.That(asked.Services[Service.Delivery].Say()).IsEqualTo("closed (NotOffered)");
        await Assert
            .That(asked.Services[Service.EatIn].Say())
            .IsEqualTo("open until 12-29 16:00, orders until 12-29 15:30 (Live)");
    }

    [Test]
    public async Task ClosedDate_KeepsTheNightBefore_AndSaysTheDayItOpens()
    {
        var timetable = Palermo with { Dates = Dates(ClosedOn("2026-12-25")) };

        await Assert
            .That(timetable.Ask("2026-12-25 00:20").Branch.Say())
            .IsEqualTo("open until 12-25 01:00, orders until 12-25 00:30 (Week)");
        await Assert.That(timetable.Ask("2026-12-25 12:00").Branch.Say()).IsEqualTo("closed, opens 12-26 09:00 (Date)");
        await Assert
            .That(timetable.Ask("2026-12-26 00:20").Services[Service.Delivery].Say())
            .IsEqualTo("closed, opens 12-26 19:00 (Date)");
    }

    [Test]
    public async Task DateWithHours_ReplacesTheWholeDay_AndTheRestFollowsIt()
    {
        var timetable = Palermo with
        {
            Dates = Dates(On("2026-12-24", Day("10:00-16:00"), delivery: Day("10:00-18:00"))),
        };
        var asked = timetable.Ask("2026-12-24 15:45");

        await Assert.That(asked.Branch.Say()).IsEqualTo("open until 12-24 16:00, no orders since 12-24 15:30 (Date)");
        await Assert.That(asked.Services[Service.Pickup].Say()).IsEqualTo(asked.Branch.Say());
        await Assert
            .That(asked.Services[Service.Delivery].Say())
            .IsEqualTo("open until 12-24 18:00, orders until 12-24 17:30 (Date)");
        await Assert.That(timetable.Ask("2026-12-24 20:00").Branch.Say()).IsEqualTo("closed, opens 12-25 09:00 (Date)");
    }

    [Test]
    public async Task ClosedPeriod_SaysTheDayItComesBack_HoweverFar()
    {
        var timetable = Palermo with { Periods = [ClosedFrom("2027-01-05", "2027-04-30")] };

        await Assert
            .That(timetable.Ask("2027-01-07 12:00").Branch.Say())
            .IsEqualTo("closed, opens 05-01 09:00 (Period)");
    }

    [Test]
    public async Task DateInsideAPeriod_WinsOverIt()
    {
        var timetable = Palermo with
        {
            Periods = [ClosedFrom("2027-01-05", "2027-01-20")],
            Dates = Dates(On("2027-01-10", Day("20:00-02:00"))),
        };

        await Assert
            .That(timetable.Ask("2027-01-07 12:00").Branch.Say())
            .IsEqualTo("closed, opens 01-10 20:00 (Period)");
        await Assert
            .That(timetable.Ask("2027-01-10 21:00").Branch.Say())
            .IsEqualTo("open until 01-11 02:00, orders until 01-11 01:30 (Date)");
    }

    [Test]
    public async Task PeriodWithNoEnd_SaysNoDay()
    {
        var timetable = Palermo with { Periods = [ClosedFrom("2027-01-05", null)] };

        await Assert.That(timetable.Ask("2027-01-07 12:00").Branch.Say()).IsEqualTo("closed (Period)");
    }

    [Test]
    public async Task PeriodWithAWeek_HasItsOwnHoursAndLastOrder()
    {
        var summer = HoursOf(Day("18:00-02:00"), delivery: Day("18:00-01:00"), lastOrder: 60);
        var timetable = Palermo with
        {
            Periods = [Period.Create(PeriodId.New(), Date("2027-01-05"), Date("2027-01-20"), summer).Value],
        };
        var asked = timetable.Ask("2027-01-07 20:00");

        await Assert.That(asked.Branch.Say()).IsEqualTo("open until 01-08 02:00, orders until 01-08 01:00 (Period)");
        await Assert
            .That(asked.Services[Service.Delivery].Say())
            .IsEqualTo("open until 01-08 01:00, orders until 01-08 00:00 (Period)");
        await Assert.That(timetable.Ask("2027-01-21 10:00").Branch.Say()).StartsWith("open until 01-21 13:00");
    }

    [Test]
    public async Task HoursLoadedForLater_CountFromTheirDay()
    {
        var timetable = Palermo with { Next = new(HoursOf(Day("12:00-15:00"), lastOrder: 10), Date("2027-01-04")) };

        await Assert.That(timetable.Ask("2027-01-03 10:00").Branch.Say()).StartsWith("open until 01-03 13:00");
        await Assert.That(timetable.Ask("2027-01-04 00:20").Branch.Say()).StartsWith("open until 01-04 01:00");
        await Assert.That(timetable.Ask("2027-01-04 02:00").Branch.Say()).IsEqualTo("closed, opens 01-04 12:00 (Week)");
        await Assert
            .That(timetable.Ask("2027-01-04 14:00").Branch.Say())
            .IsEqualTo("open until 01-04 15:00, orders until 01-04 14:50 (Week)");
    }

    [Test]
    public async Task Pause_ComesBackByItself()
    {
        var timetable = Palermo with { Live = [Paused("2026-12-29 21:00", "2026-12-29 21:40")] };

        await Assert.That(timetable.Ask("2026-12-29 21:10").Branch.Say()).IsEqualTo("closed, opens 12-29 21:40 (Live)");
        await Assert.That(timetable.Ask("2026-12-29 21:40").Branch.Say()).StartsWith("open until 12-30 01:00");
    }

    [Test]
    public async Task PauseThatEndsWhenItIsClosed_SaysTheNextOpening_AndNotItsOwnEnd()
    {
        var timetable = Palermo with { Live = [Paused("2026-12-29 23:00", "2026-12-30 01:40")] };

        await Assert.That(timetable.Ask("2026-12-29 23:30").Branch.Say()).IsEqualTo("closed, opens 12-30 09:00 (Live)");
    }

    [Test]
    public async Task PauseThatWasEndedBefore_SaysNothingMore()
    {
        var pause = Paused("2026-12-29 21:00", "2026-12-29 21:40") with { EndedAt = At("2026-12-29 21:15") };
        var timetable = Palermo with { Live = [pause] };

        await Assert.That(timetable.Ask("2026-12-29 21:14").Branch.Say()).IsEqualTo("closed, opens 12-29 21:15 (Live)");
        await Assert.That(timetable.Ask("2026-12-29 21:15").Branch.IsOpen).IsTrue();
    }

    [Test]
    public async Task PauseOfOneWayOfServing_LeavesTheOthers()
    {
        var timetable = Palermo with { Live = [Paused("2026-12-29 21:00", "2026-12-29 21:40", Service.Delivery)] };
        var asked = timetable.Ask("2026-12-29 21:10");

        await Assert.That(asked.Branch.IsOpen).IsTrue();
        await Assert.That(asked.Services[Service.Pickup].IsOpen).IsTrue();
        await Assert.That(asked.Services[Service.Delivery].Say()).IsEqualTo("closed, opens 12-29 21:40 (Live)");
    }

    [Test]
    public async Task PauseOfEverything_ReachesTheOnesWithTheirOwnHours()
    {
        var timetable = Palermo with { Live = [Paused("2026-12-29 21:00", "2026-12-29 21:40")] };

        await Assert
            .That(timetable.Ask("2026-12-29 21:10").Services[Service.Delivery].Say())
            .IsEqualTo("closed, opens 12-29 21:40 (Live)");
    }

    [Test]
    public async Task ExtraOpening_IsJoinedToTheShiftItTouches()
    {
        var timetable = Palermo with { Live = [Opened("2026-12-29 17:00", "2026-12-29 19:00")] };

        await Assert
            .That(timetable.Ask("2026-12-29 18:00").Branch.Say())
            .IsEqualTo("open until 12-30 01:00, orders until 12-30 00:30 (Live)");
    }

    [Test]
    public async Task ExtraOpening_WinsOverAClosedDate()
    {
        var timetable = Palermo with
        {
            Dates = Dates(ClosedOn("2026-12-29")),
            Live = [Opened("2026-12-29 20:00", "2026-12-29 22:00")],
        };

        await Assert
            .That(timetable.Ask("2026-12-29 20:30").Branch.Say())
            .IsEqualTo("open until 12-29 22:00, orders until 12-29 21:30 (Live)");
    }

    [Test]
    public async Task FoodTruck_IsOpenAtItsStops_AndSaysTheNextOne()
    {
        await Assert.That(FoodTruck.Ask("2026-12-28 12:00").Branch.Say()).IsEqualTo("closed, opens 12-29 12:00 (Stop)");
        await Assert
            .That(FoodTruck.Ask("2026-12-29 13:00").Branch.Say())
            .IsEqualTo("open until 12-29 15:00, orders until 12-29 15:00 (Stop)");
    }

    [Test]
    public async Task FoodTruck_WithACancelledStop_WaitsForTheNextOne()
    {
        var timetable = FoodTruck with { Stops = [Weekly(DayOfWeek.Tuesday, "12:00-15:00", cancelled: "2026-12-29")] };

        await Assert.That(timetable.Ask("2026-12-29 13:00").Branch.Say()).IsEqualTo("closed, opens 01-05 12:00 (Stop)");
    }

    [Test]
    public async Task FoodTruck_WithNoStopsAhead_SaysNoDay()
    {
        var timetable = FoodTruck with { Stops = [Once("2026-12-29", "12:00-15:00")] };

        await Assert.That(timetable.Ask("2026-12-29 12:00").Branch.IsOpen).IsTrue();
        await Assert.That(timetable.Ask("2026-12-29 15:00").Branch.Say()).IsEqualTo("closed (Stop)");
    }

    [Test]
    public async Task FoodTruck_WithSeveralStopsInADay_IsOpenAtEach()
    {
        var stops = Enumerable.Range(8, 8).Select(hour => Weekly(DayOfWeek.Tuesday, $"{hour:00}:00-{hour:00}:30"));
        var timetable = FoodTruck with { Stops = [.. stops] };

        await Assert.That(timetable.Ask("2026-12-29 15:10").Branch.IsOpen).IsTrue();
        await Assert.That(timetable.Ask("2026-12-29 14:40").Branch.Say()).IsEqualTo("closed, opens 12-29 15:00 (Stop)");
    }

    [Test]
    public async Task FoodTruck_StaysLongerAtItsStop_AndOpensNowhereWithoutOne()
    {
        var timetable = FoodTruck with
        {
            Live = [Opened("2026-12-29 15:00", "2026-12-29 16:00"), Opened("2026-12-31 12:00", "2026-12-31 15:00")],
        };

        await Assert.That(timetable.Ask("2026-12-29 14:00").Branch.Say()).StartsWith("open until 12-29 16:00");
        await Assert.That(timetable.Ask("2026-12-29 15:30").Branch.Say()).EndsWith("(Live)");
        await Assert.That(timetable.Ask("2026-12-31 13:00").Branch.Say()).IsEqualTo("closed, opens 01-05 12:00 (Stop)");
    }

    [Test]
    [Arguments("2026-12-29 23:00", "2026-12-30 00:00", "2026-12-29 23:30", true)]
    [Arguments("2026-12-29 09:00", "2026-12-29 10:00", "2026-12-29 09:30", false)]
    public async Task ExtraOpeningOfAFoodTruck_OnlyMakesAStopLonger(string from, string to, string at, bool open)
    {
        var timetable = FoodTruck with
        {
            Stops = [Weekly(DayOfWeek.Tuesday, "20:00-23:00")],
            Live = [Opened(from, to)],
        };

        await Assert.That(timetable.Ask(at).Branch.IsOpen).IsEqualTo(open);
    }

    [Test]
    public async Task ExtraOpeningsOfAFoodTruck_ThatTouchEachOther_MakeAStopLonger()
    {
        var timetable = FoodTruck with
        {
            Live =
            [
                Opened("2026-12-29 16:00", "2026-12-29 17:00", Service.EatIn),
                Opened("2026-12-29 15:00", "2026-12-29 16:00"),
                Opened("2026-12-29 17:30", "2026-12-29 18:00"),
            ],
        };

        await Assert
            .That(timetable.Ask("2026-12-29 14:00").Services[Service.EatIn].OpenUntil)
            .IsEqualTo(At("2026-12-29 17:00"));
        await Assert.That(timetable.Ask("2026-12-29 14:00").Branch.OpenUntil).IsEqualTo(At("2026-12-29 16:00"));
        await Assert.That(timetable.Ask("2026-12-29 17:45").Branch.IsOpen).IsFalse();
    }

    [Test]
    public async Task FoodTruck_IsOnlyClosedByADateOrAPeriod()
    {
        var ofADate = FoodTruck with { Dates = Dates(On("2026-12-29", Day("12:00-18:00")), ClosedOn("2027-01-05")) };
        var ofAPeriod = FoodTruck with
        {
            Periods =
            [
                Period
                    .Create(PeriodId.New(), Date("2026-12-28"), Date("2027-01-03"), HoursOf(Day("09:00-18:00")))
                    .Value,
            ],
        };

        await Assert.That(ofADate.Ask("2026-12-29 13:00").Branch.Say()).IsEqualTo("closed, opens 01-12 12:00 (Date)");
        await Assert
            .That(ofAPeriod.Ask("2026-12-29 13:00").Branch.Say())
            .IsEqualTo("closed, opens 01-05 12:00 (Period)");
    }

    [Test]
    public async Task WeekWithNoHours_IsClosed_AndSaysNoDay()
    {
        await Assert.That(Of(HoursOf(DayHours.Closed)).Ask("2026-12-29 12:00").Branch.Say()).IsEqualTo("closed (Week)");
        await Assert.That(Of(hours: null).Ask("2026-12-29 12:00").Branch.Say()).IsEqualTo("closed (Week)");
    }

    [Test]
    public async Task LastOrder_IsTheOneOfTheDayThatCloses_AndNotOfTheNext()
    {
        var timetable = Of(HoursOf(DayHours.AllDay, lastOrder: 30)) with
        {
            Next = new(HoursOf(DayHours.Closed, lastOrder: 10), Date("2027-01-04")),
        };
        const string UntilTheLastNight = "open until 01-04 05:00, orders until 01-04 04:30 (Week)";

        await Assert.That(timetable.Ask("2026-12-29 12:00").Branch.Say()).IsEqualTo(UntilTheLastNight);
        await Assert
            .That(timetable.Ask("2026-12-29 12:00", InService with { LastDay = Date("2027-01-03") }).Branch.Say())
            .IsEqualTo(UntilTheLastNight);
    }

    [Test]
    public async Task WhatWasChangedForOneWayOfServing_WinsOverWhatWasChangedForAll()
    {
        var timetable = Palermo with
        {
            Live =
            [
                Opened("2026-12-29 14:00", "2026-12-29 18:00"),
                Paused("2026-12-29 14:00", "2026-12-29 15:00", Service.Delivery),
            ],
        };
        var services = timetable.Ask("2026-12-29 14:30").Services;

        await Assert.That(services[Service.Pickup].Say()).StartsWith("open until 12-29 18:00");
        await Assert.That(services[Service.Delivery].Say()).IsEqualTo("closed, opens 12-29 15:00 (Live)");
    }

    /// <summary>
    /// Whoever opens for less than the last order wants to sell. The end of a normal shift is as always.
    /// </summary>
    [Test]
    [Arguments(
        "2026-12-29 15:00",
        "2026-12-29 15:20",
        "2026-12-29 15:10",
        "open until 12-29 15:20, orders until 12-29 15:20 (Live)"
    )]
    [Arguments(
        "2026-12-29 15:00",
        "2026-12-29 15:30",
        "2026-12-29 15:10",
        "open until 12-29 15:30, orders until 12-29 15:30 (Live)"
    )]
    [Arguments(
        "2026-12-29 15:00",
        "2026-12-29 15:31",
        "2026-12-29 15:02",
        "open until 12-29 15:31, no orders since 12-29 15:01 (Live)"
    )]
    [Arguments(
        "2026-12-30 00:55",
        "2026-12-30 01:20",
        "2026-12-30 01:10",
        "open until 12-30 01:20, orders until 12-30 01:20 (Live)"
    )]
    [Arguments(
        "2026-12-29 23:00",
        "2026-12-30 01:20",
        "2026-12-30 01:10",
        "open until 12-30 01:20, no orders since 12-30 00:50 (Live)"
    )]
    public async Task OpeningNoLongerThanTheLastOrder_TakesOrdersUntilItCloses(
        string from,
        string until,
        string at,
        string expected
    )
    {
        var timetable = Palermo with { Live = [Opened(from, until)] };

        await Assert.That(timetable.Ask(at).Branch.Say()).IsEqualTo(expected);
    }

    [Test]
    public async Task ShiftNoLongerThanTheLastOrder_TakesOrdersUntilItCloses()
    {
        var alone = Of(HoursOf(Day("12:00-12:20", "19:00-23:00")));
        var together = Of(HoursOf(Day("12:00-12:20", "12:20-12:40")));

        await Assert
            .That(alone.Ask("2026-12-29 12:10").Branch.Say())
            .IsEqualTo("open until 12-29 12:20, orders until 12-29 12:20 (Week)");
        await Assert
            .That(together.Ask("2026-12-29 12:15").Branch.Say())
            .IsEqualTo("open until 12-29 12:40, no orders since 12-29 12:10 (Week)");
    }

    /// <summary>What is left of a night after a pause is no opening of its own.</summary>
    [Test]
    public async Task EndOfAShift_AfterAPause_TakesNoMoreOrdersThanWithoutIt()
    {
        var timetable = Palermo with { Live = [Paused("2026-12-29 23:00", "2026-12-30 00:40")] };

        await Assert
            .That(timetable.Ask("2026-12-30 00:45").Branch.Say())
            .IsEqualTo("open until 12-30 01:00, no orders since 12-30 00:30 (Week)");
    }

    /// <summary>Martin opened delivery until two, and then the lights went off and Juana paused everything.</summary>
    [Test]
    public async Task PauseOfEverything_StopsWhatWasOpenedOnItsOwnBefore_AndComesBackToIt()
    {
        var timetable = Palermo with
        {
            Live =
            [
                Opened("2026-12-29 15:00", "2026-12-29 18:00", Service.Delivery),
                Paused("2026-12-29 15:30", "2026-12-29 16:00"),
            ],
        };

        await Assert
            .That(timetable.Ask("2026-12-29 15:40").Services[Service.Delivery].Say())
            .IsEqualTo("closed, opens 12-29 16:00 (Live)");
        await Assert.That(timetable.Ask("2026-12-29 16:10").Services[Service.Delivery].IsOpen).IsTrue();
        await Assert.That(timetable.Ask("2026-12-29 16:10").Branch.IsOpen).IsFalse();
    }

    [Test]
    public async Task WayOfServing_ThatIsOpenedAfterEverythingWasPaused_IsOpen()
    {
        var timetable = Palermo with
        {
            Live =
            [
                Paused("2026-12-29 20:00", "2026-12-29 23:00"),
                Opened("2026-12-29 20:30", "2026-12-29 22:30", Service.Delivery),
            ],
        };
        var asked = timetable.Ask("2026-12-29 21:00");

        await Assert.That((asked.Branch.IsOpen, asked.Services[Service.Delivery].IsOpen)).IsEqualTo((false, true));
    }

    /// <summary>
    /// The doors stay open when a way of serving is paused, but nobody is told that a branch takes orders when no way
    /// of it does.
    /// </summary>
    [Test]
    [Arguments("Pickup", "Pickup", true, false)]
    [Arguments("Pickup,Delivery", "Pickup", true, true)]
    [Arguments("Pickup", null, true, true)]
    [Arguments("", null, true, true)]
    public async Task Branch_TakesOrders_OnlyWhenSomeWayOfServingDoes(
        string offers,
        string? paused,
        bool isOpen,
        bool acceptsOrders
    )
    {
        var timetable = Of(HoursOf(Day("09:00-13:00")));
        if (paused is not null)
            timetable = timetable with
            {
                Live = [Paused("2026-12-29 10:00", "2026-12-29 11:00", Enum.Parse<Service>(paused))],
            };

        var offered = offers.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<Service>).ToHashSet();
        var asked = Opening.At(isBusinessActive: true, InService, offered, timetable, At("2026-12-29 10:30"));

        await Assert.That((asked.Branch.IsOpen, asked.Branch.AcceptsOrders)).IsEqualTo((isOpen, acceptsOrders));
        await Assert.That(asked.Branch.OrdersUntil is null).IsEqualTo(!acceptsOrders);
    }

    /// <summary>
    /// What a branch says is never later than the last of its ways of serving: nobody is told an hour at which none
    /// takes orders.
    /// </summary>
    [Test]
    [Arguments("Delivery", "12-29 23:00")]
    [Arguments("Pickup,Delivery", "12-30 01:00")]
    [Arguments("", "12-30 01:00")]
    public async Task Branch_TakesOrders_UntilTheLastOfItsWaysOfServing(string offers, string expected)
    {
        var timetable = Of(HoursOf(Day("09:00-01:00"), Day("09:00-23:00"), lastOrder: 0));
        var offered = offers.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<Service>).ToHashSet();

        var asked = Opening.At(isBusinessActive: true, InService, offered, timetable, At("2026-12-29 22:00"));

        await Assert
            .That(
                BuenosAires
                    .ClockAt(asked.Branch.OrdersUntil!.Value)
                    .ToString("MM-dd HH:mm", CultureInfo.InvariantCulture)
            )
            .IsEqualTo(expected);
        await Assert.That(asked.Branch.OpenUntil).IsEqualTo(At("2026-12-30 01:00"));
    }

    /// <summary>Delivery never closes, so it takes orders until the doors do, and pickup stops before.</summary>
    [Test]
    public async Task Branch_TakesOrders_WhileAWayThatNeverClosesDoes()
    {
        var timetable = Of(HoursOf(Day("09:00-23:00"), DayHours.AllDay, lastOrder: 0)) with
        {
            Live = [Paused("2026-12-29 22:00", "2026-12-29 22:40", Service.Pickup)],
        };

        var asked = Opening.At(
            isBusinessActive: true,
            InService,
            new HashSet<Service> { Service.Pickup, Service.Delivery },
            timetable,
            At("2026-12-29 21:10")
        );

        await Assert.That(asked.Services[Service.Delivery].OrdersUntil).IsNull();
        await Assert.That(asked.Services[Service.Pickup].OrdersUntil).IsEqualTo(At("2026-12-29 22:00"));
        await Assert
            .That((asked.Branch.AcceptsOrders, asked.Branch.OrdersUntil))
            .IsEqualTo((true, At("2026-12-29 23:00")));
    }

    /// <summary>
    /// Doors until eleven, that stop taking orders half an hour before, and only delivery, until ten.
    /// </summary>
    [Test]
    [Arguments("2026-12-29 21:30", true, "2026-12-29 22:00")]
    [Arguments("2026-12-29 22:10", false, null)]
    [Arguments("2026-12-29 22:40", false, null)]
    public async Task Branch_SaysNoHourForOrders_OnceItsWaysOfServingClosed(string at, bool accepts, string? until)
    {
        var timetable = Of(HoursOf(Day("09:00-23:00"), Day("09:00-22:00"), lastOrder: 30, deliveryLastOrder: 0));

        var asked = Opening.At(
            isBusinessActive: true,
            InService,
            new HashSet<Service> { Service.Delivery },
            timetable,
            At(at)
        );

        await Assert.That((asked.Branch.IsOpen, asked.Branch.AcceptsOrders)).IsEqualTo((true, accepts));
        await Assert.That(asked.Branch.OrdersUntil).IsEqualTo(until is null ? null : At(until));
    }
}
