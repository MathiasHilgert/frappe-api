using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>A date with hours says the ones of every way of serving that has its own, whichever of the two was loaded first.</summary>
public sealed class ServiceWithItsOwnLaterTests
{
    private static readonly DateTimeOffset Now = At("2027-02-08 13:00");
    private static readonly Hours Usual = HoursOf(Day("08:00-20:00"));
    private static readonly Hours WithDelivery = HoursOf(Day("08:00-20:00"), delivery: Day("12:00-15:00"));

    [Test]
    public async Task Week_IsRefused_WhenADateAheadDoesNotSayTheService()
    {
        var schedule = Loaded(Usual, On("2027-02-12", Day("10:00-17:00")));

        var refused = Plan(schedule, WithDelivery);

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.LoadedWithoutServicesCode);
        await Assert.That(refused.Error.Message).Contains("2027-02-12 (delivery)");
        await Assert.That(schedule.Hours).IsEqualTo(Usual);
    }

    [Test]
    public async Task Week_IsRefused_WhenAPeriodAheadDoesNotSayTheService()
    {
        var schedule = Loaded(Usual);
        Must(Load(schedule, Between("2027-03-01", "2027-03-10")));

        var refused = Plan(schedule, WithDelivery);

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.LoadedWithoutServicesCode);
        await Assert.That(refused.Error.Message).Contains("2027-03-01 to 2027-03-10 (delivery)");
    }

    /// <summary>The date is after the first day of the next hours in one, and before it in the other.</summary>
    [Test]
    [Arguments("2027-02-10", false)]
    [Arguments("2027-02-15", true)]
    public async Task NextHours_LookOnlyAtTheDaysTheyCountOn(string from, bool isTaken)
    {
        var schedule = Loaded(Usual, On("2027-02-12", Day("10:00-17:00")));

        var planned = schedule.PlanNext(
            new(WithDelivery, Date(from)),
            hasStops: false,
            isInService: true,
            EveryService,
            Now
        );

        await Assert.That(planned.IsSuccess).IsEqualTo(isTaken);
    }

    /// <summary>The date follows the next hours, which have none for delivery. Without them it is of the week, which has.</summary>
    [Test]
    public async Task NextHours_AreNotTakenAway_WhenADateWasLoadedForThem()
    {
        var schedule = Loaded(WithDelivery);
        Must(schedule.PlanNext(new(Usual, Date("2027-02-10")), hasStops: false, isInService: true, EveryService, Now));
        Must(Load(schedule, On("2027-02-12", Day("10:00-17:00"))));

        var refused = schedule.UnplanNext(isInService: true, EveryService, Now);

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.LoadedWithoutServicesCode);
    }

    [Test]
    public async Task Week_IsRefused_WhenTheDateIsToday()
    {
        var schedule = Loaded(Usual, On("2027-02-08", Day("10:00-17:00")));

        await Assert.That(Plan(schedule, WithDelivery).IsFailure).IsTrue();
    }

    /// <summary>It names each one, the dates first, so that all are put right at once.</summary>
    [Test]
    public async Task Week_NamesEveryDayThatDoesNotSayTheService()
    {
        var schedule = Loaded(Usual, On("2027-02-13", Day("10:00-17:00")), On("2027-02-12", Day("10:00-17:00")));
        Must(Load(schedule, Between("2027-03-01", "2027-03-10")));

        var refused = Plan(schedule, WithDelivery);

        await Assert
            .That(refused.Error.Message)
            .EndsWith("2027-02-12 (delivery); 2027-02-13 (delivery); 2027-03-01 to 2027-03-10 (delivery).");
    }

    /// <summary>One that began and goes on is still to be served. One that ended is not.</summary>
    [Test]
    [Arguments("2027-02-10", false)]
    [Arguments("2027-02-11", true)]
    public async Task Week_LooksAtAPeriodUntilItsLastDay(string today, bool isTaken)
    {
        var schedule = Loaded(Usual);
        Must(Load(schedule, Between("2027-02-09", "2027-02-10")));

        var planned = schedule.Plan(
            WithDelivery,
            hasStops: false,
            isInService: true,
            EveryService,
            At($"{today} 13:00")
        );

        await Assert.That(planned.IsSuccess).IsEqualTo(isTaken);
    }

    /// <summary>From the first day of the next hours on, the week that changes says nothing.</summary>
    [Test]
    public async Task Week_DoesNotLookAtTheDaysOfTheNextHours()
    {
        var schedule = Loaded(Usual, On("2027-02-12", Day("10:00-17:00")));
        Must(schedule.PlanNext(new(Usual, Date("2027-02-10")), hasStops: false, isInService: true, EveryService, Now));

        await Assert.That(Plan(schedule, WithDelivery).IsSuccess).IsTrue();
    }

    /// <summary>The way out that the refusal tells: a date and a period may say the hours of a service before the week does.</summary>
    [Test]
    public async Task Week_IsTaken_OnceWhatIsLoadedSaysTheService()
    {
        var schedule = Loaded(Usual, On("2027-02-12", Day("10:00-17:00")));
        Must(Load(schedule, On("2027-02-12", Day("10:00-17:00"), delivery: Day("12:00-15:00"))));
        Must(Load(schedule, Between("2027-03-01", "2027-03-10", delivery: Day("12:00-15:00"))));

        await Assert.That(Plan(schedule, WithDelivery).IsSuccess).IsTrue();
        await Assert.That(schedule.Hours).IsEqualTo(WithDelivery);
    }

    [Test]
    public async Task ClosedDate_AndOneThatPassed_StopNoWeek()
    {
        var schedule = Loaded(Usual, On("2027-02-12", DayHours.Closed), On("2027-02-08", Day("10:00-17:00")));

        var planned = schedule.Plan(
            WithDelivery,
            hasStops: false,
            isInService: true,
            EveryService,
            At("2027-02-09 13:00")
        );

        await Assert.That(planned.IsSuccess).IsTrue();
    }

    private static Schedule Loaded(Hours hours, params SpecialDate[] dates)
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, Now);
        Must(Plan(schedule, hours));
        foreach (var date in dates)
            Must(Load(schedule, date));

        return schedule;
    }

    private static Period Between(string first, string last, DayHours? delivery = null) =>
        Period.Create(PeriodId.New(), Date(first), Date(last), HoursOf(Day("10:00-17:00"), delivery)).Value;

    private static Result Plan(Schedule schedule, Hours hours) =>
        schedule.Plan(hours, hasStops: false, isInService: true, EveryService, Now);

    private static Result Load(Schedule schedule, Period period) =>
        schedule.Load(period, Loading.Replaces, hasStops: false, isInService: true, Now);

    private static Result Load(Schedule schedule, SpecialDate date) =>
        schedule.Load(date, Loading.Replaces, hasStops: false, isInService: true, Now);
}
