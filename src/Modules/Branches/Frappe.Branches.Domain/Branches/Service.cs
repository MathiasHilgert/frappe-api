namespace Frappe.Branches.Domain.Branches;

/// <summary>How a branch serves. Where none is said, it is the branch itself: whether its doors are open.</summary>
internal enum Service
{
    /// <summary>
    /// At its tables. Whether a waiter comes, or people order at the till and sit down, is not told apart yet: that belongs to the
    /// module of tables, which does not exist.
    /// </summary>
    EatIn = 0,
    Pickup = 1,
    Delivery = 2,
}
