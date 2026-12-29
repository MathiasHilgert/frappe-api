using Frappe.Branches.Domain.Options;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>A part of the day with a name, such as lunch, on some days of the week. It informs, and opens or closes nothing.</summary>
internal sealed record Moment
{
    private Moment(MomentCode code, IReadOnlyList<DayOfWeek> days, Shift shift)
    {
        Code = code;
        Days = days;
        Shift = shift;
    }

    public MomentCode Code { get; }

    /// <summary>From Monday to Sunday.</summary>
    public IReadOnlyList<DayOfWeek> Days { get; }

    public Shift Shift { get; }

    public static Result<Moment> Create(MomentCode code, IReadOnlyCollection<DayOfWeek> days, Shift shift)
    {
        ArgumentNullException.ThrowIfNull(days);
        return days.Count == 0
            ? TimetableErrors.MomentWithNoDays
            : new Moment(code, [.. Week.Days.Where(days.Contains)], shift);
    }

    public static Moment FromStorage(MomentCode code, IReadOnlyList<DayOfWeek> days, Shift shift) =>
        new(code, days, shift);

    public bool Equals(Moment? other) =>
        other is not null && Code == other.Code && Shift == other.Shift && Days.SequenceEqual(other.Days);

    public override int GetHashCode() => HashCode.Combine(Code, Shift, Days.Count);
}
