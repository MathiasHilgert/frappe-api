using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Schedules.Events;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>
/// A food truck is at its stop of every Tuesday, from five to half past eleven, and at eight to nine somebody moved
/// that stop to Friday by mistake: tonight stayed as it was. Whoever puts it back changes tonight too, as if nobody had
/// moved it. 16 February 2027 is a Tuesday.
/// </summary>
public sealed class StopPutBackTests
{
    private const string Hours = "17:00-23:30";

    private static readonly DateTimeOffset Evening = At("2027-02-16 20:52");
    private static readonly StopSpot Park = new(
        new("AR-02000010"),
        StopPlace.Of("Parque", "Otra 100", point: null),
        IsPublic: true
    );

    private readonly StopId _id = StopId.New();

    [Test]
    [Arguments(Hours, "2027-02-16 23:00")]
    [Arguments("17:00-22:00", "2027-02-16 21:30")]
    [Arguments("20:00-23:59", "2027-02-16 23:45")]
    public async Task Stop_ThatIsPutBack_IsTonightAsItIsSaidNow(string shift, string stillOpen)
    {
        var truck = Moved();

        Must(Load(truck, Every(DayOfWeek.Tuesday, "2027-02-16", shift), Evening));

        var end = shift[6..];
        await Assert.That(IsOpen(truck, stillOpen)).IsTrue();
        await Assert.That(IsOpen(truck, $"2027-02-16 {end}")).IsFalse();
        await Assert.That(IsOpen(truck, "2027-02-19 21:00")).IsFalse();
        await Assert.That(IsOpen(truck, "2027-02-23 21:00")).IsTrue();
        await Assert.That(truck.Stops.Count(one => one.IsOn(Date("2027-02-16")))).IsEqualTo(1);
        await Assert.That(truck.Stops.Single(one => one.IsOn(Date("2027-02-09"))).Shift).IsEqualTo(Shift(Hours));
    }

    /// <summary>
    /// Those hours are over by now: tonight goes on until its end, and the new ones are of the next Tuesday.
    /// </summary>
    [Test]
    public async Task Stop_ThatIsPutBackInTheMorning_StaysForTonight()
    {
        var truck = Moved();

        Must(Load(truck, Every(DayOfWeek.Tuesday, "2027-02-16", "10:00-12:00"), Evening));

        await Assert.That(IsOpen(truck, "2027-02-16 23:00")).IsTrue();
        await Assert.That(IsOpen(truck, "2027-02-23 11:00")).IsTrue();
        await Assert.That(IsOpen(truck, "2027-02-23 21:00")).IsFalse();
    }

    [Test]
    public async Task Stop_ThatIsPutBackElsewhere_IsThereTonight()
    {
        var truck = Moved();

        Must(Load(truck, Every(DayOfWeek.Tuesday, "2027-02-16", Hours, Park), Evening));

        var at = truck.AsTimetable(hasStops: true).StopAt(At("2027-02-16 21:00"))!;
        await Assert.That((at.Place, at.Id)).IsEqualTo((Park.Place, _id));
    }

    /// <summary>It goes one day alone, and is put back on it.</summary>
    [Test]
    public async Task SingleStop_ThatIsPutBack_IsAsItWas()
    {
        var truck = TruckWith(Single("2027-02-16"));
        Must(Load(truck, Single("2027-02-18"), Evening));

        Must(Load(truck, Single("2027-02-16"), Evening));

        await Assert.That(truck.Stops.Single()).IsEqualTo(Single("2027-02-16"));
    }

    /// <summary>What was hidden of tonight is shown only by its own act, that asks for the password.</summary>
    [Test]
    public async Task Stop_WhoseTonightIsHidden_IsNotShownByPuttingItBack()
    {
        var truck = Moved();
        Must(truck.HideStop(_id, isHeardOf: true, Evening));
        Must(truck.PublishStop(_id, isInService: true, Evening));

        var shown = Load(truck, Every(DayOfWeek.Tuesday, "2027-02-16", Hours), Evening);
        Must(Load(truck, Every(DayOfWeek.Friday, "2027-02-17", Hours, Square with { IsPublic = false }), Evening));
        Must(Load(truck, Every(DayOfWeek.Tuesday, "2027-02-16", Hours, Square with { IsPublic = false }), Evening));

        await Assert.That(shown.Error).IsEqualTo(StopErrors.ShownApart);
        await Assert.That(truck.Stops.Any(one => one.IsPublic)).IsFalse();
    }

    /// <summary>It left at three, and goes again from four on: what it did is written, and is no other stop.</summary>
    [Test]
    public async Task Stop_ThatGoesTwiceInOneDay_IsNotLostWhileTheTruckIsThere()
    {
        var truck = TruckWith(Every(DayOfWeek.Tuesday, "2027-02-09", "12:00-15:00"));
        Must(Load(truck, Every(DayOfWeek.Friday, "2027-02-09", "12:00-15:00"), At("2027-02-16 13:00")));
        Must(Load(truck, Every(DayOfWeek.Tuesday, "2027-02-16", "16:00-20:00"), At("2027-02-16 13:05")));

        Must(Load(truck, Every(DayOfWeek.Tuesday, "2027-02-16", "14:00-20:00"), At("2027-02-16 16:30")));

        await Assert.That(IsOpen(truck, "2027-02-16 17:00")).IsTrue();
        await Assert.That(IsOpen(truck, "2027-02-23 14:30")).IsTrue();
    }

    /// <summary>
    /// Tonight is over at twenty to midnight, though somebody opened until one: with a later end it goes on from next
    /// Tuesday, as an edit of a stop that nobody moved, and the truck is still open there.
    /// </summary>
    [Test]
    [Arguments(Hours)]
    [Arguments("17:00-23:59")]
    [Arguments("17:00-01:30")]
    public async Task Stop_ThatIsPutBackOnceTonightIsOver_GoesOnFromTheNextDay(string shift)
    {
        var (late, truck) = (At("2027-02-16 23:40"), TruckWith(Every(DayOfWeek.Tuesday, "2027-02-09", Hours)));
        Must(truck.Change(Opened("2027-02-16 23:00", "2027-02-17 01:00"), hasStops: true, At("2027-02-16 23:00")));
        Must(Load(truck, Every(DayOfWeek.Friday, "2027-02-09", Hours), late));

        Must(Load(truck, Every(DayOfWeek.Tuesday, "2027-02-16", shift), late));

        await Assert.That(IsOpen(truck, "2027-02-17 00:30")).IsTrue();
        await Assert.That(IsOpen(truck, "2027-02-17 01:10")).IsFalse();
        await Assert.That(IsOpen(truck, "2027-02-23 21:00")).IsTrue();
    }

    /// <summary>
    /// It went at lunch and is there again since four: whoever changes that never takes it away from where it is.
    /// </summary>
    [Test]
    public async Task SecondVisitOfToday_IsNotLost()
    {
        var truck = TruckWith(Every(DayOfWeek.Tuesday, "2027-02-09", "12:00-15:00"));
        Must(Load(truck, Every(DayOfWeek.Friday, "2027-02-09", "12:00-15:00"), At("2027-02-16 13:00")));
        Must(Load(truck, Every(DayOfWeek.Tuesday, "2027-02-16", "16:00-20:00"), At("2027-02-16 15:30")));

        var refused = Load(truck, Every(DayOfWeek.Tuesday, "2027-02-16", "14:00-20:00"), At("2027-02-16 16:30"));

        await Assert.That(refused.Error).IsEqualTo(StopErrors.Overlaps);
        await Assert.That(IsOpen(truck, "2027-02-16 17:00")).IsTrue();
    }

    [Test]
    public async Task ManyChangesOfMind_LeaveNothingBehind()
    {
        var truck = Moved();
        for (var index = 0; index < 30; index++)
        {
            Must(Load(truck, Every(DayOfWeek.Tuesday, "2027-02-16", Hours), Evening));
            Must(Load(truck, Every(DayOfWeek.Friday, "2027-02-17", Hours), Evening));
        }

        Must(Load(truck, Every(DayOfWeek.Tuesday, "2027-02-16", Hours), Evening));

        var told = truck.Events().OfType<ScheduleChanged>().Last().Schedule.Stops;
        await Assert.That(told.Single().Id).IsEqualTo(_id);
        await Assert.That(truck.Stops.Count).IsEqualTo(2);
    }

    /// <summary>Another stop that somebody loaded there meanwhile is not moved aside.</summary>
    [Test]
    public async Task Stop_ThatIsPutBackOverAnotherOne_IsRefused()
    {
        var truck = Moved();
        Must(Load(truck, WeeklyFrom(DayOfWeek.Tuesday, "2027-02-23", null, "18:00-20:00"), Evening));
        var before = truck.Stops.ToList();

        var refused = Load(truck, Every(DayOfWeek.Tuesday, "2027-02-16", Hours), Evening);

        await Assert.That(refused.Error).IsEqualTo(StopErrors.Overlaps);
        await Assert.That(truck.Stops.SequenceEqual(before)).IsTrue();
    }

    private static bool IsOpen(Schedule truck, string at) => truck.AsTimetable(hasStops: true).Ask(at).Branch.IsOpen;

    private static Result Load(Schedule truck, Stop stop, DateTimeOffset now) => truck.Load(stop, WorkingTruck, now);

    private static Schedule TruckWith(Stop stop)
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(Load(truck, stop, At("2027-02-09 08:00")));
        return truck;
    }

    private Schedule Moved()
    {
        var truck = TruckWith(Every(DayOfWeek.Tuesday, "2027-02-09", Hours));
        Must(Load(truck, Every(DayOfWeek.Friday, "2027-02-09", Hours), Evening));
        return truck;
    }

    private Stop Every(DayOfWeek day, string first, string shift, StopSpot? spot = null) =>
        Stop.Weekly(_id, day, Date(first), lastDay: null, Shift(shift), spot ?? Square).Value;

    private Stop Single(string day) => Stop.Once(_id, Date(day), Shift(Hours), Square);
}
