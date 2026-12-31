namespace Frappe.Branches.Domain.Schedules;

/// <summary>What a change of the moment is of.</summary>
internal enum LiveScope
{
    /// <summary>The whole branch, in every way it serves.</summary>
    All = 0,
    EatIn = 1,
    Pickup = 2,
    Delivery = 3,
}
