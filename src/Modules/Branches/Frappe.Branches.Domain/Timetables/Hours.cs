using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>The hours of a branch in a normal week, and the ones each way of serving has of its own.</summary>
internal sealed record Hours(Week Week, LastOrder LastOrder, IReadOnlyDictionary<Service, ServiceHours> Services)
{
    /// <summary>Seven days with three moments of hours apart are as many as anybody says.</summary>
    public const int MaxMoments = 21;

    /// <summary>The parts of the day with a name, in their order.</summary>
    public IReadOnlyList<Moment> Moments { get; init; } = [];

    /// <summary>The ways of serving that do not follow the hours of the branch.</summary>
    public IEnumerable<Service> WithTheirOwn =>
        Services.Where(service => service.Value.Week is not null).Select(service => service.Key).Order();

    /// <summary>
    /// The same hours with these moments. One is at one time on each day, and two of them may overlap.
    /// </summary>
    public static Result<Hours> With(Hours hours, IReadOnlyList<Moment> moments)
    {
        ArgumentNullException.ThrowIfNull(hours);
        ArgumentNullException.ThrowIfNull(moments);
        if (moments.Count > MaxMoments)
            return TimetableErrors.TooManyMoments;

        var said = moments.SelectMany(moment => moment.Days.Select(day => (moment.Code, day))).ToList();
        if (said.Count != said.Distinct().Count())
            return TimetableErrors.MomentRepeated;

        return hours with
        {
            Moments =
            [
                .. moments
                    .OrderBy(moment => moment.Shift.StartMinute)
                    .ThenBy(moment => moment.Code.Value, StringComparer.Ordinal)
                    .ThenBy(moment => ((int)moment.Days[0] + 6) % 7),
            ],
        };
    }

    /// <summary>
    /// Whether there is any day that it opens for one of these ways of serving. The hours of one that is not offered
    /// open nothing. While none is said, any will do.
    /// </summary>
    public bool OpensFor(IReadOnlyCollection<Service> offers) =>
        (offers is { Count: > 0 } ? offers : Enum.GetValues<Service>()).Any(service => !WeekOf(service).IsClosed);

    /// <summary>The week of a way of serving, or of the branch when none is said.</summary>
    public Week WeekOf(Service? service) => OwnOf(service)?.Week ?? Week;

    /// <summary>The last order of a way of serving, or of the branch when none is said.</summary>
    public LastOrder LastOrderOf(Service? service) => OwnOf(service)?.LastOrder ?? LastOrder;

    /// <summary>
    /// The shifts that a day of work with these limits would cut, among the days these hours are for.
    /// </summary>
    /// <param name="limits">The day of work.</param>
    /// <param name="days">The days these hours are for.</param>
    /// <param name="of">What these hours are, when they are not the ones of every week.</param>
    public IEnumerable<LoadedShift> CutBy(DayLimits limits, DaySpan days, string? of = null) =>
        from service in WithTheirOwn.Select(service => (Service?)service).Prepend(null)
        from day in Week.Days
        where days.Has(day)
        from shift in WeekOf(service)[day].CutBy(limits)
        select new LoadedShift(shift, of is null ? $"{day}" : $"{day} {of}", service);

    public bool Equals(Hours? other) =>
        other is not null
        && Week.Equals(other.Week)
        && LastOrder == other.LastOrder
        && Moments.SequenceEqual(other.Moments)
        && Services.Count == other.Services.Count
        && Services.All(own => other.Services.TryGetValue(own.Key, out var others) && own.Value == others);

    public override int GetHashCode() => HashCode.Combine(Week, LastOrder, Services.Count, Moments.Count);

    private ServiceHours? OwnOf(Service? service) => service is { } one ? Services.GetValueOrDefault(one) : null;
}
