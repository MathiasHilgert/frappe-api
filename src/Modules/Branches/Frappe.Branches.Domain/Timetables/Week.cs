using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>What is open on each day of a week. Every day is said, also the ones it is closed.</summary>
internal sealed class Week : IEquatable<Week>
{
    private readonly IReadOnlyDictionary<DayOfWeek, DayHours> _days;

    private Week(IReadOnlyDictionary<DayOfWeek, DayHours> days) => _days = days;

    /// <summary>From Monday to Sunday.</summary>
    public static IReadOnlyList<DayOfWeek> Days { get; } =
    [
        DayOfWeek.Monday,
        DayOfWeek.Tuesday,
        DayOfWeek.Wednesday,
        DayOfWeek.Thursday,
        DayOfWeek.Friday,
        DayOfWeek.Saturday,
        DayOfWeek.Sunday,
    ];

    /// <summary>Whether no day has any hours.</summary>
    public bool IsClosed => _days.Values.All(day => day.IsClosed);

    public DayHours this[DayOfWeek day] => _days[day];

    public static Result<Week> Create(IReadOnlyDictionary<DayOfWeek, DayHours> days)
    {
        ArgumentNullException.ThrowIfNull(days);
        return Days.All(days.ContainsKey)
            ? new Week(Days.ToDictionary(day => day, day => days[day]))
            : TimetableErrors.DaysMissing;
    }

    public static Week FromStorage(IReadOnlyDictionary<DayOfWeek, DayHours> days) => new(days);

    public bool Equals(Week? other) => other is not null && Days.All(day => this[day].Equals(other[day]));

    public override bool Equals(object? obj) => Equals(obj as Week);

    public override int GetHashCode() => Days.Aggregate(default(int), (hash, day) => HashCode.Combine(hash, this[day]));
}
