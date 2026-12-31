namespace Frappe.Branches.Domain.Schedules;

/// <summary>
/// What a change of the moment is of. Each one has a bit of its own, so two that are written at once are none of them.
/// </summary>
internal enum LiveScope
{
    /// <summary>The whole branch, in every way it serves.</summary>
    All = 1,
    EatIn = 2,
    Pickup = 4,
    Delivery = 8,
}
