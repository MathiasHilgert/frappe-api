using System.Globalization;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Openings;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.UnitTests;

/// <summary>
/// Palermo, the branch of the design: from 9 to 13 and from 19 to 1 every day, with delivery from 19 to 2, the last
/// order 30 minutes before each closing and a day of work that ends at 05:00. Each test says what is different.
/// </summary>
internal static class TimetableBuilder
{
    public static readonly LocalZone BuenosAires = LocalZone.Create("America/Argentina/Buenos_Aires").Value;
    public static readonly LocalZone NewYork = LocalZone.Create("America/New_York").Value;

    /// <summary>
    /// What a schedule is asked for: of a branch or of a food truck, that works or is being prepared.
    /// </summary>
    public static readonly ScheduledBranch WorkingBranch = new() { HasStops = false, IsInService = true };
    public static readonly ScheduledBranch BranchInPreparation = new() { HasStops = false, IsInService = false };
    public static readonly ScheduledBranch WorkingTruck = new() { HasStops = true, IsInService = true };
    public static readonly ScheduledBranch TruckInPreparation = new() { HasStops = true, IsInService = false };

    public static readonly IReadOnlySet<Service> EveryService = Enum.GetValues<Service>().ToHashSet();

    public static readonly BranchLife InService = new(
        new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero),
        LastDay: null,
        ClosedForGoodAt: null
    );

    /// <summary>A square of Palermo, that others may see.</summary>
    public static StopSpot Square { get; } =
        new(new("AR-02000010"), StopPlace.Of("Plaza Serrano", "Serrano 1500", point: null), IsPublic: true);

    public static Timetable Palermo { get; } =
        Of(HoursOf(Day("09:00-13:00", "19:00-01:00"), delivery: Day("19:00-02:00")));

    public static Timetable FoodTruck { get; } =
        Of(hours: null) with
        {
            OpensOnlyAtStops = true,
            Stops = [Weekly(DayOfWeek.Tuesday, "12:00-15:00")],
        };

    public static Timetable Of(Hours? hours, LocalZone? zone = null, string dayEnd = "05:00") =>
        new(
            OpensOnlyAtStops: false,
            [new(DateOnly.MinValue, zone ?? BuenosAires, Time(dayEnd))],
            hours,
            Next: null,
            Dates(),
            [],
            [],
            []
        );

    /// <summary>The same hours every day.</summary>
    public static Hours HoursOf(
        DayHours every,
        DayHours? delivery = null,
        int lastOrder = 30,
        int? deliveryLastOrder = null
    )
    {
        Dictionary<Service, ServiceHours> services = [];
        if (delivery is not null || deliveryLastOrder is not null)
        {
            services[Service.Delivery] = new(
                delivery is null ? null : EveryDay(delivery),
                deliveryLastOrder is { } minutes ? LastOrder.Create(minutes).Value : null
            );
        }

        return new(EveryDay(every), LastOrder.Create(lastOrder).Value, services);
    }

    public static Week EveryDay(DayHours hours) => Week.Create(Week.Days.ToDictionary(day => day, _ => hours)).Value;

    /// <summary>A week that is closed but on one day.</summary>
    public static Hours Only(DayOfWeek open, params string[] shifts) =>
        new(
            Week.Create(Week.Days.ToDictionary(day => day, day => day == open ? Day(shifts) : DayHours.Closed)).Value,
            LastOrder.AtClosing,
            new Dictionary<Service, ServiceHours>()
        );

    public static DayHours Day(params string[] shifts) => DayHours.Create([.. shifts.Select(Shift)]).Value;

    /// <summary>A day of work that ends at the same hour as the one before it.</summary>
    public static DayLimits EndsAt(string text) => new(Time(text), Time(text));

    public static Shift Shift(string text) => Domain.Timetables.Shift.Create(Time(text[..5]), Time(text[6..])).Value;

    public static Stop Weekly(DayOfWeek weekday, string shift, params string[] cancelled) =>
        cancelled.Aggregate(
            Stop.Weekly(StopId.New(), weekday, new(2026, 1, 1), lastDay: null, Shift(shift), Square).Value,
            (stop, day) => stop.Cancelling(Date(day), isCancelled: true)
        );

    public static Stop WeeklyFrom(DayOfWeek weekday, string first, string? last, string shift) =>
        Stop.Weekly(StopId.New(), weekday, Date(first), last is null ? null : Date(last), Shift(shift), Square).Value;

    public static Stop Once(string day, string shift) => Stop.Once(StopId.New(), Date(day), Shift(shift), Square);

    public static IReadOnlyDictionary<DateOnly, SpecialDate> Dates(params SpecialDate[] dates) =>
        dates.ToDictionary(date => date.Day);

    public static SpecialDate ClosedOn(string day) => new(Date(day), DayPlan.Closed);

    public static SpecialDate On(string day, DayHours branch, DayHours? delivery = null)
    {
        Dictionary<Service, DayHours> services = [];
        if (delivery is not null)
            services[Service.Delivery] = delivery;

        return new(Date(day), new(branch, services));
    }

    public static Period ClosedFrom(string first, string? last) =>
        Period.Create(PeriodId.New(), Date(first), last is null ? null : Date(last), hours: null).Value;

    public static LiveChange Paused(string from, string until, Service? service = null) =>
        new(LiveChangeId.New(), service, IsOpen: false, At(from), At(until), Reason: null);

    public static LiveChange Opened(string from, string until, Service? service = null) =>
        new(LiveChangeId.New(), service, IsOpen: true, At(from), At(until), Reason: null);

    public static DateOnly Date(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static TimeOnly Time(string text) => TimeOnly.ParseExact(text, "HH:mm", CultureInfo.InvariantCulture);

    /// <summary>What a clock on the wall of Buenos Aires shows, three hours behind UTC all year.</summary>
    public static DateTimeOffset At(string text) =>
        new(DateTime.ParseExact(text, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), TimeSpan.FromHours(-3));

    public static DateTimeOffset Utc(string text) =>
        new(DateTime.ParseExact(text, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), TimeSpan.Zero);

    public static OpeningStatus Ask(this Timetable timetable, string at, BranchLife? life = null) =>
        timetable.Ask(At(at), life);

    public static OpeningStatus Ask(this Timetable timetable, DateTimeOffset at, BranchLife? life = null) =>
        Opening.At(isBusinessActive: true, life ?? InService, EveryService, timetable, at);

    /// <summary>
    /// A line that is read at a glance: open or not, whether it takes orders, who says so and until when.
    /// </summary>
    public static string Say(this Openness openness)
    {
        var state = openness switch
        {
            { IsOpen: false, OpensAt: null } => "closed",
            { IsOpen: false } => $"closed, opens {Clock(openness.OpensAt)}",
            { OpenUntil: null } => "open, never closes",
            { AcceptsOrders: false } =>
                $"open until {Clock(openness.OpenUntil)}, no orders since {Clock(openness.OrdersUntil)}",
            _ => $"open until {Clock(openness.OpenUntil)}, orders until {Clock(openness.OrdersUntil)}",
        };
        return $"{state} ({openness.DecidedBy})";
    }

    private static string Clock(DateTimeOffset? instant) =>
        BuenosAires.ClockAt(instant!.Value).ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);
}
