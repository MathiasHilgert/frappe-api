using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Schedules.Events;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>
/// A food truck stops on Tuesdays from twelve to three, and is never open without a place: an extra opening only makes that stop longer, also
/// once it took the place of another one or the one it leaned on is over. 16 February 2027 is a Tuesday.
/// </summary>
public sealed class OpeningWithNoPlaceTests
{
    /// <summary>The control: alone, it touches no stop.</summary>
    [Test]
    public async Task Opening_ThatTouchesNoStop_IsRefused()
    {
        var truck = Truck();

        var opened = Open(truck, "11:20", "11:40");

        await Assert.That(opened).IsEqualTo("branches.stop.needs_a_place");
    }

    /// <summary>It would end the one that reaches the stop, and close the truck: the one there was goes on.</summary>
    [Test]
    [Arguments(false, "12:00", "11:25")]
    [Arguments(true, "12:30", "11:35")]
    public async Task OpeningAgain_ForLessThanTheStopNeeds_IsRefused_AndTheOneBeforeGoesOn(
        bool isPaused,
        string until,
        string then
    )
    {
        var truck = Truck();
        await Assert.That(Open(truck, "11:00", until)).IsEqualTo("opened");
        if (isPaused)
            Must(truck.Change(Paused("2027-02-16 11:10", "2027-02-16 11:30"), hasStops: true, On("11:10")));

        var before = IsOpen(truck, then);
        var again = Open(truck, "11:20", "11:40");

        await Assert
            .That((before, again, IsOpen(truck, then), Told(truck, then)))
            .IsEqualTo((true, "branches.stop.needs_a_place", true, "11:00"));
    }

    /// <summary>After the stop, whoever opens again for less time is still where the first one began.</summary>
    [Test]
    public async Task OpeningAgain_AfterTheStop_ForLess_IsTaken()
    {
        var truck = Truck();
        await Assert.That(Open(truck, "14:50", "17:00")).IsEqualTo("opened");

        var again = Open(truck, "15:20", "15:40");

        await Assert.That((again, IsOpen(truck, "15:30"), IsOpen(truck, "15:50"))).IsEqualTo(("opened", true, false));
    }

    /// <summary>The one of a way of serving reached the stop only through the one of the whole branch.</summary>
    [Test]
    public async Task OpeningThatLeanedOnAnother_EndsWithIt()
    {
        var truck = Truck();
        var all = Opened("2027-02-16 11:00", "2027-02-16 12:00");
        Must(truck.Change(all, hasStops: true, On("11:00")));
        await Assert.That(Open(truck, "11:10", "11:50", Service.EatIn)).IsEqualTo("opened");
        var before = IsOpen(truck, "11:15", Service.EatIn);

        Must(truck.End(all.Id, isOpen: true, hasStops: true, On("11:20")));

        var left = truck.Live.Single(change => change.Service == Service.EatIn);
        await Assert
            .That((before, IsOpen(truck, "11:30", Service.EatIn), left.End, Told(truck, "11:30")))
            .IsEqualTo((true, false, On("11:20"), string.Empty));
    }

    private static DateTimeOffset On(string hour) => At($"2027-02-16 {hour}");

    private static string Open(Schedule truck, string from, string until, Service? service = null)
    {
        var done = truck.Change(Opened($"2027-02-16 {from}", $"2027-02-16 {until}", service), hasStops: true, On(from));
        return done.IsSuccess ? "opened" : done.Error.Code;
    }

    private static bool IsOpen(Schedule truck, string hour, Service? service = null)
    {
        var said = truck.AsTimetable(hasStops: true).Ask(On(hour));
        return (service is { } one ? said.Services[one] : said.Branch).IsOpen;
    }

    /// <summary>The openings that others heard last that are on, and that would be at an hour.</summary>
    private static string Told(Schedule truck, string hour) =>
        string.Join(
            ' ',
            truck
                .Events()
                .OfType<ScheduleLiveChanged>()
                .Last()
                .Schedule.InForce.Where(change => change.IsOpen && change.IsInForceAt(On(hour)))
                .Select(change => $"{BuenosAires.ClockAt(change.From):HH:mm}")
        );

    private static Schedule Truck()
    {
        var truck = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(
            truck.Load(
                WeeklyFrom(DayOfWeek.Tuesday, "2027-02-09", last: null, "12:00-15:00"),
                hasStops: true,
                isInService: true,
                At("2027-02-09 08:00")
            )
        );
        return truck;
    }
}
