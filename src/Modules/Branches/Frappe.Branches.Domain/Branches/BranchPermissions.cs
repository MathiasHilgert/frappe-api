namespace Frappe.Branches.Domain.Branches;

/// <summary>
/// What may be done with the branches of a business. Every owner holds all of them today; they are apart for the day somebody
/// runs only one branch.
/// </summary>
internal static class BranchPermissions
{
    public const string View = "branches.branch.view";
    public const string Edit = "branches.branch.edit";

    /// <summary>Creates one, deletes it before it ever worked and puts it in service.</summary>
    public const string Create = "branches.branch.create";

    /// <summary>All of them, in the order they are told.</summary>
    public static IReadOnlyList<string> All { get; } = [Create, Edit, View];
}
