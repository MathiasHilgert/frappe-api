namespace Frappe.Branches.Domain.Branches;

/// <summary>How a branch serves. Where none is said, it is the branch itself: whether its doors are open.</summary>
internal enum Service
{
    EatIn = 0,
    Pickup = 1,
    Delivery = 2,
}
