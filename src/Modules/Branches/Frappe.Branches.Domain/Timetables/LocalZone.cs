using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>The time zone of a place, by its IANA name, as <c>America/Argentina/Buenos_Aires</c>.</summary>
internal sealed record LocalZone : IValueObject<string>
{
    public const int MaxLength = 64;

    private readonly TimeZoneInfo _zone;

    private LocalZone(TimeZoneInfo zone) => _zone = zone;

    public string Value => _zone.Id;

    public static Result<LocalZone> Create(string? value) =>
        value is { Length: > 0 and <= MaxLength }
        && TimeZoneInfo.TryFindSystemTimeZoneById(value, out var zone)
        && zone.HasIanaId
            ? new LocalZone(zone)
            : TimetableErrors.UnknownZone;

    public static LocalZone FromStorage(string value) => new(TimeZoneInfo.FindSystemTimeZoneById(value));

    /// <summary>The date and the hour that a clock on the wall shows there.</summary>
    public DateTime ClockAt(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, _zone).DateTime;

    /// <summary>The same instant, with the offset its clocks have then.</summary>
    public DateTimeOffset There(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, _zone);

    /// <summary>
    /// The instant a clock on the wall shows this. When the clocks go forward, an hour that is skipped is the first one that
    /// exists; when they go back, an hour that happens twice is the first of the two.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <param name="minute">The minutes since its midnight; more than a day for an hour of the next one.</param>
    public DateTimeOffset InstantOf(DateOnly day, int minute)
    {
        var clock = day.ToDateTime(TimeOnly.MinValue).AddMinutes(minute);
        while (_zone.IsInvalidTime(clock))
            clock = clock.AddMinutes(1);

        var offset = _zone.IsAmbiguousTime(clock)
            ? _zone.GetAmbiguousTimeOffsets(clock).Max()
            : _zone.GetUtcOffset(clock);
        return new DateTimeOffset(clock, offset).ToUniversalTime();
    }

    public override string ToString() => Value;
}
