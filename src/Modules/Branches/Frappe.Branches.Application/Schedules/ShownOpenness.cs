using Frappe.Branches.Domain.Openings;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>Whether something is open, and until when. Every instant is told with the offset of the branch.</summary>
/// <param name="IsOpen">Whether it is open.</param>
/// <param name="OpenUntil">When it closes. None while it is closed, and for what never closes.</param>
/// <param name="OpensAt">When it opens. None while it is open, and when nothing that is loaded says it.</param>
/// <param name="AcceptsOrders">Whether it still takes orders. It may stop some minutes before it closes.</param>
/// <param name="OrdersUntil">When the last order of this opening is taken, also once that passed.</param>
/// <param name="DecidedBy">What says so: the business, the life of the branch, a date, the week.</param>
internal sealed record ShownOpenness(
    bool IsOpen,
    DateTimeOffset? OpenUntil,
    DateTimeOffset? OpensAt,
    bool AcceptsOrders,
    DateTimeOffset? OrdersUntil,
    OpeningLayer DecidedBy
)
{
    public static ShownOpenness Of(Openness openness, Func<DateTimeOffset, DateTimeOffset> there)
    {
        ArgumentNullException.ThrowIfNull(openness);
        ArgumentNullException.ThrowIfNull(there);
        return new(
            openness.IsOpen,
            There(openness.OpenUntil),
            There(openness.OpensAt),
            openness.AcceptsOrders,
            There(openness.OrdersUntil),
            openness.DecidedBy
        );

        DateTimeOffset? There(DateTimeOffset? instant) => instant is { } one ? there(one) : null;
    }
}
