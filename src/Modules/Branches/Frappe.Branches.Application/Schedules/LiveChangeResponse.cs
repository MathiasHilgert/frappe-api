using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>A pause, or an extra opening. Every instant is told with the offset of the branch.</summary>
/// <param name="Id">What ends it before its time.</param>
/// <param name="Service">What it is of: the whole branch, or one way it serves.</param>
/// <param name="IsOpen">Whether it opens. If not, it pauses.</param>
/// <param name="From">Since when.</param>
/// <param name="Until">When it ends by itself.</param>
/// <param name="Reason">Why it pauses, when somebody said it: a code of <c>/v1/branch-options</c>.</param>
internal sealed record LiveChangeResponse(
    Guid Id,
    LiveScope Service,
    bool IsOpen,
    DateTimeOffset From,
    DateTimeOffset Until,
    string? Reason
)
{
    public static LiveChangeResponse Of(LiveChange change, Timetable timetable)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(timetable);
        return new(
            change.Id.Value,
            LiveScopes.ScopeOf(change.Service),
            change.IsOpen,
            timetable.ThereAt(change.From.StartOfSecond()),
            timetable.ThereAt(change.Until),
            change.Reason?.Value
        );
    }
}
