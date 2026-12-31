using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Infrastructure.Persistence.Schedules;

/// <summary>
/// The hours of a branch in one column, since they are always read and replaced whole. A day is <c>closed</c>, <c>all_day</c> or
/// its shifts, as <c>["09:00-13:00", "19:00-01:00"]</c>.
/// </summary>
internal static class StoredHours
{
    private const string Closed = "closed";
    private const string AllDay = "all_day";
    private const string DayKey = "day";
    private const string WeekKey = "week";
    private const string LastOrderKey = "last_order";
    private const string ServicesKey = "services";
    private const string MomentsKey = "moments";
    private const string MomentKey = "moment";
    private const string DaysKey = "days";
    private const string HoursKey = "hours";

    public static string Write(Hours hours)
    {
        ArgumentNullException.ThrowIfNull(hours);
        JsonObject services = [];
        foreach (var (service, own) in hours.Services.OrderBy(one => one.Key))
        {
            services[Name(service)] = new JsonObject
            {
                [WeekKey] = own.Week is null ? null : Write(own.Week),
                [LastOrderKey] = own.LastOrder?.Value,
            };
        }

        return new JsonObject
        {
            [WeekKey] = Write(hours.Week),
            [LastOrderKey] = hours.LastOrder.Value,
            [ServicesKey] = services,
            [MomentsKey] = new JsonArray([.. hours.Moments.Select(Write)]),
        }.ToJsonString();
    }

    public static Hours Read(string written)
    {
        var hours = JsonNode.Parse(written)!.AsObject();
        var services = hours[ServicesKey]!.AsObject();
        return new(
            ReadWeek(hours[WeekKey]!),
            LastOrder.FromStorage(hours[LastOrderKey]!.GetValue<int>()),
            Enum.GetValues<Service>()
                .Where(service => services.ContainsKey(Name(service)))
                .ToDictionary(service => service, service => ReadService(services[Name(service)]!))
        )
        {
            // The ones that were kept before there were moments have none.
            Moments = [.. (hours[MomentsKey]?.AsArray() ?? []).Select(moment => ReadMoment(moment!))],
        };
    }

    /// <summary>What is open on a date: the day of the branch, and of each way of serving that has its own.</summary>
    public static string WritePlan(DayPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        JsonObject services = [];
        foreach (var (service, own) in plan.Services.OrderBy(one => one.Key))
            services[Name(service)] = Write(own);

        return new JsonObject { [DayKey] = Write(plan.Branch), [ServicesKey] = services }.ToJsonString();
    }

    public static DayPlan ReadPlan(string written)
    {
        var plan = JsonNode.Parse(written)!.AsObject();
        var services = plan[ServicesKey]!.AsObject();
        return new(
            ReadDay(plan[DayKey]!),
            Enum.GetValues<Service>()
                .Where(service => services.ContainsKey(Name(service)))
                .ToDictionary(service => service, service => ReadDay(services[Name(service)]!))
        );
    }

    private static JsonObject Write(Week week)
    {
        JsonObject days = [];
        foreach (var day in Week.Days)
            days[Name(day)] = Write(week[day]);

        return days;
    }

    private static JsonNode Write(DayHours day) =>
        day switch
        {
            { IsAllDay: true } => JsonValue.Create(AllDay),
            { IsClosed: true } => JsonValue.Create(Closed),
            _ => new JsonArray([.. day.Shifts.Select(shift => (JsonNode)JsonValue.Create(shift.ToString()))]),
        };

    private static JsonNode Write(Moment moment) =>
        new JsonObject
        {
            [MomentKey] = moment.Code.Value,
            [DaysKey] = new JsonArray([.. moment.Days.Select(day => (JsonNode)JsonValue.Create(Name(day)))]),
            [HoursKey] = moment.Shift.ToString(),
        };

    private static Moment ReadMoment(JsonNode moment)
    {
        var days = moment[DaysKey]!.AsArray().Select(day => day!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        return Moment.FromStorage(
            new(moment[MomentKey]!.GetValue<string>()),
            [.. Week.Days.Where(day => days.Contains(Name(day)))],
            ReadShift(moment[HoursKey]!.GetValue<string>())
        );
    }

    private static ServiceHours ReadService(JsonNode own) =>
        new(
            own[WeekKey] is { } week ? ReadWeek(week) : null,
            own[LastOrderKey] is { } minutes ? LastOrder.FromStorage(minutes.GetValue<int>()) : null
        );

    private static Week ReadWeek(JsonNode week) =>
        Week.FromStorage(Week.Days.ToDictionary(day => day, day => ReadDay(week[Name(day)]!)));

    private static DayHours ReadDay(JsonNode day)
    {
        if (day is JsonArray shifts)
            return DayHours.FromStorage([.. shifts.Select(shift => ReadShift(shift!.GetValue<string>()))]);

        return day.GetValue<string>() switch
        {
            Closed => DayHours.Closed,
            AllDay => DayHours.AllDay,
            _ => throw new FormatException("It is not a day that this version of the platform writes."),
        };
    }

    private static Shift ReadShift(string shift) => Shift.FromStorage(Hour(shift[..5]), Hour(shift[6..]));

    private static TimeOnly Hour(string text) => TimeOnly.ParseExact(text, "HH:mm", CultureInfo.InvariantCulture);

    private static string Name<T>(T value)
        where T : struct, Enum => JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString());
}
