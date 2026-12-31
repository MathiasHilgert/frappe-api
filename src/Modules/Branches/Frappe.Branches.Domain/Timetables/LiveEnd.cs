using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>
/// When a change of the moment ends, as somebody says it: after some minutes, at an instant, or with the day of work.
/// </summary>
internal sealed record LiveEnd
{
    private readonly int? _minutes;
    private readonly DateTimeOffset? _until;

    private LiveEnd(int? minutes, DateTimeOffset? until) => (_minutes, _until) = (minutes, until);

    /// <summary>One of the three, and only one.</summary>
    public static Result<LiveEnd> Create(int? minutes, DateTimeOffset? until, bool restOfDay)
    {
        var said = (minutes is null ? 0 : 1) + (until is null ? 0 : 1) + (restOfDay ? 1 : 0);
        return said == 1 && minutes is not <= 0 ? new LiveEnd(minutes, until) : TimetableErrors.LiveEndInvalid;
    }

    /// <summary>
    /// The instant. A day of work is never longer than a few days, so nothing is added to it further.
    /// </summary>
    /// <param name="now">When it begins.</param>
    /// <param name="endOfDay">When the day of work ends.</param>
    public DateTimeOffset Of(DateTimeOffset now, DateTimeOffset endOfDay) =>
        this switch
        {
            { _until: { } until } => until.ToUniversalTime(),
            { _minutes: { } minutes } => minutes > (endOfDay - now).TotalMinutes
                ? DateTimeOffset.MaxValue
                : now.AddMinutes(minutes),
            _ => endOfDay,
        };
}
