namespace Frappe.Branches.Contracts;

/// <summary>Some branches that work.</summary>
/// <param name="Branches">The branches.</param>
/// <param name="Next">What to ask the next page with; none when there is no more.</param>
public sealed record BranchPage(IReadOnlyList<BranchSnapshot> Branches, Guid? Next);
