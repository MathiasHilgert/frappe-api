namespace Frappe.Branches.Contracts;

/// <summary>Whether a way of serving is open at an instant.</summary>
/// <param name="IsOpen">Whether it is open.</param>
/// <param name="AcceptsOrders">Whether it still takes orders. It may stop some minutes before it closes.</param>
/// <param name="OpenUntil">When it closes. None while it is closed, and for what never closes.</param>
/// <param name="OrdersUntil">When the last order of this opening is taken.</param>
/// <param name="OpensAt">When it opens. None while it is open, and when nothing that is loaded says it.</param>
/// <param name="DecidedBy">
/// What says so: <c>business</c>, <c>life</c>, <c>not_offered</c>, <c>live</c>, <c>date</c>, <c>period</c>, <c>week</c>
/// or <c>stop</c>.
/// </param>
public sealed record OpeningFacts(
    bool IsOpen,
    bool AcceptsOrders,
    DateTimeOffset? OpenUntil,
    DateTimeOffset? OrdersUntil,
    DateTimeOffset? OpensAt,
    string DecidedBy
);
