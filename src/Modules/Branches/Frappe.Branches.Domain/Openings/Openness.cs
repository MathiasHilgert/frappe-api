using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Domain.Openings;

/// <summary>Whether something is open at an instant, and until when.</summary>
/// <param name="IsOpen">Whether it is open.</param>
/// <param name="AcceptsOrders">Whether it still takes orders. It stops some minutes before it closes.</param>
/// <param name="DecidedBy">The layer that says so.</param>
/// <param name="OpenUntil">When it closes. None while it is closed, and for what never closes.</param>
/// <param name="OrdersUntil">When the last order of this opening is taken, also once that passed.</param>
/// <param name="OpensAt">When it opens. None while it is open, and when nothing that is loaded says it.</param>
/// <param name="Reason">Why it is closed, when whoever closed that date or paused it said it.</param>
internal sealed record Openness(
    bool IsOpen,
    bool AcceptsOrders,
    OpeningLayer DecidedBy,
    DateTimeOffset? OpenUntil,
    DateTimeOffset? OrdersUntil,
    DateTimeOffset? OpensAt,
    ClosingReasonCode? Reason = null
);
