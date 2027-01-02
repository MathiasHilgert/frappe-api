using Frappe.Branches.Domain.Options;

namespace Frappe.Branches.Domain.Branches;

/// <summary>What a new branch is made from: a type, or another branch of the business. Never both, and never none.</summary>
internal abstract record BranchSource
{
    private BranchSource() { }

    /// <summary>It starts as its type proposes.</summary>
    internal sealed record ByType(BranchTypeCode Type) : BranchSource;

    /// <summary>
    /// It takes from the other one its type, what it offers, its tags, its week with the one that comes next, and when its
    /// day ends. If its address is hidden, so is the one of the new branch. Never its name, its address, its contact, its
    /// description, its dates nor its history.
    /// </summary>
    internal sealed record CopyOf(BranchId Branch) : BranchSource;
}
