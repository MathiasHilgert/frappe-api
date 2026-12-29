using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>What somebody changed at the moment: a pause, or being open outside the hours. It always ends by itself.</summary>
/// <param name="Service">The way of serving it is of; none for the whole branch.</param>
/// <param name="IsOpen">Whether it opens. If not, it pauses.</param>
/// <param name="From">Since when.</param>
/// <param name="Until">When it ends by itself.</param>
/// <param name="EndedAt">When it was ended before that.</param>
internal sealed record LiveChange(
    Service? Service,
    bool IsOpen,
    DateTimeOffset From,
    DateTimeOffset Until,
    DateTimeOffset? EndedAt
)
{
    /// <summary>The first instant it says nothing of.</summary>
    public DateTimeOffset End => EndedAt < Until ? EndedAt.Value : Until;

    public bool IsInForceAt(DateTimeOffset instant) => From <= instant && instant < End;
}
