using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>
/// What somebody changed at the moment: a pause, or being open outside the hours. It always ends by itself.
/// </summary>
/// <param name="Id">What tells it from the next one: whoever ends an old one never ends a newer.</param>
/// <param name="Service">The way of serving it is of; none for the whole branch.</param>
/// <param name="IsOpen">Whether it opens. If not, it pauses.</param>
/// <param name="From">Since when.</param>
/// <param name="Until">When it ends by itself.</param>
/// <param name="Reason">Why it pauses, when somebody said it.</param>
internal sealed record LiveChange(
    LiveChangeId Id,
    Service? Service,
    bool IsOpen,
    DateTimeOffset From,
    DateTimeOffset Until,
    ClosingReasonCode? Reason
)
{
    /// <summary>When it was ended before that.</summary>
    public DateTimeOffset? EndedAt { get; init; }

    /// <summary>The first instant it says nothing of.</summary>
    public DateTimeOffset End => EndedAt < Until ? EndedAt.Value : Until;

    public bool IsInForceAt(DateTimeOffset instant) => From <= instant && instant < End;
}
