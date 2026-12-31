using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>
/// A food truck is at its weekly stop, from five to half past eleven, and at eight to nine somebody says it goes in the morning: tonight
/// stays as it is. 16 February 2027 is a Tuesday.
/// </summary>
public sealed class StopOfTonightTests
{
    private static readonly DateTimeOffset Evening = At("2027-02-16 20:52");
    private static readonly DateOnly Today = Date("2027-02-16");

    /// <summary>Whoever hides a place hides it now, where it is tonight too.</summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task PlaceThatIsHidden_IsHiddenTonightToo(bool isElsewhere)
    {
        var stop = Tuesdays("2027-02-09", null, "17:00-23:30");
        var truck = TruckWith(stop);
        var place = isElsewhere ? StopPlace.Of("Casa", street: null, point: null) : Square.Place;

        Must(Put(truck, stop, "10:00-12:00", Square with { Place = place, IsPublic = false }));

        await Assert.That(truck.Stops.Any(one => one.IsOn(Today))).IsTrue();
        await Assert.That(truck.Stops.Any(one => one.IsPublic)).IsFalse();
    }

    /// <summary>Its hours changed first, so where it is tonight is written apart by then.</summary>
    [Test]
    public async Task PlaceThatIsHidden_AfterItsHoursChanged_IsHiddenTonightToo()
    {
        var stop = Tuesdays("2027-02-09", null, "17:00-23:30");
        var truck = TruckWith(stop);
        Must(Put(truck, stop, "10:00-12:00", Square));

        Must(Load(truck, Tuesdays("2027-02-17", null, "10:00-12:00", stop.Id, Square with { IsPublic = false })));

        await Assert.That(truck.Stops.Any(one => one.IsOn(Today))).IsTrue();
        await Assert.That(truck.Stops.Any(one => one.IsPublic)).IsFalse();
    }

    /// <summary>The ones that end today are apart from the ones that go on, and are as many at most.</summary>
    [Test]
    public async Task StopsThatEndToday_HaveAMaximumToo()
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        for (var index = 0; index < Schedule.MaxWeeklyStops; index++)
            Must(Load(truck, Tuesdays("2027-02-16", "2027-02-16", $"22:{index:00}-22:{index + 1:00}")));

        var another = Load(truck, Tuesdays("2027-02-16", "2027-02-16", "23:00-23:30"));

        await Assert.That(another.Error).IsEqualTo(StopErrors.TooMany);
    }

    [Test]
    public async Task Tonight_TakesNoPlaceAmongTheTwenty()
    {
        var stop = Tuesdays("2027-02-09", null, "17:00-23:30");
        var truck = TruckWith(stop);
        for (var index = 1; index < Schedule.MaxWeeklyStops; index++)
            Must(Load(truck, WeeklyFrom(DayOfWeek.Friday, "2027-02-19", null, $"06:{index:00}-06:{index + 1:00}")));

        Must(Put(truck, stop, "10:00-12:00", Square));
        Must(Load(truck, Tuesdays("2027-02-17", null, "11:00-13:00", stop.Id)));

        await Assert
            .That(truck.StopsAhead(Evening).Count)
            .IsEqualTo(Schedule.MaxWeeklyStops + 1)
            .Because("tonight goes on");
    }

    /// <summary>It ended its last day at seven: it is of the past, whatever hour is said now.</summary>
    [Test]
    [Arguments("10:00-12:00")]
    [Arguments("21:00-22:00")]
    public async Task StopWithNoDayLeft_DoesNotComeBack(string shift)
    {
        var stop = Tuesdays("2027-02-09", "2027-02-16", "17:00-19:00");
        var truck = TruckWith(stop);

        var refused = Load(truck, Tuesdays("2027-02-09", "2027-02-23", shift, stop.Id));

        await Assert.That(refused.Error).IsEqualTo(StopErrors.Passed);
    }

    /// <summary>It could never be taken away after.</summary>
    [Test]
    public async Task WeeklyStop_WithNoDayButOneThatPassed_IsNotLoaded()
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));

        var refused = Load(truck, Tuesdays("2027-02-16", "2027-02-16", "10:00-12:00"));
        var untilFriday = Load(truck, Tuesdays("2027-02-16", "2027-02-19", "10:00-12:00"));
        var next = Tuesdays("2027-02-16", "2027-02-23", "10:00-12:00");
        Must(Load(truck, next));
        var later = Tuesdays("2027-02-23", null, "14:00-16:00");
        Must(Load(truck, later));
        var broughtBack = Load(truck, Tuesdays("2027-02-16", "2027-02-16", "14:00-16:00", later.Id));

        await Assert.That((refused.Error, untilFriday.Error)).IsEqualTo((StopErrors.Passed, StopErrors.Passed));
        await Assert.That(broughtBack.Error).IsEqualTo(StopErrors.Passed);
    }

    /// <summary>It opened before its hour, so it is there already.</summary>
    [Test]
    public async Task TruckThatOpenedEarly_StaysForTonight()
    {
        var stop = Tuesdays("2027-02-09", null, "21:30-23:30");
        var truck = TruckWith(stop);
        Must(truck.Change(Opened("2027-02-16 20:00", "2027-02-16 22:00"), hasStops: true, At("2027-02-16 20:00")));

        Must(Put(truck, stop, "10:00-12:00", Square));

        await Assert.That(truck.Stops.Single(one => one.IsOn(Today)).Shift).IsEqualTo(stop.Shift);
        await Assert.That(truck.AsTimetable(hasStops: true).Ask("2027-02-16 20:52").Branch.IsOpen).IsTrue();
    }

    private static Stop Tuesdays(string first, string? last, string shift, StopId? id = null, StopSpot? spot = null) =>
        Stop.Weekly(
            id ?? StopId.New(),
            DayOfWeek.Tuesday,
            Date(first),
            last is null ? null : Date(last),
            Shift(shift),
            spot ?? Square
        ).Value;

    private static Result Put(Schedule truck, Stop stop, string shift, StopSpot spot) =>
        Load(truck, Tuesdays("2027-02-09", null, shift, stop.Id, spot));

    private static Result Load(Schedule truck, Stop stop) =>
        truck.Load(stop, hasStops: true, isInService: true, Evening);

    private static Schedule TruckWith(Stop stop)
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(truck.Load(stop, hasStops: true, isInService: true, At("2027-02-09 08:00")));
        return truck;
    }
}
