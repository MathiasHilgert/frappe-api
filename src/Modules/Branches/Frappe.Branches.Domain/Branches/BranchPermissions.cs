namespace Frappe.Branches.Domain.Branches;

/// <summary>
/// What may be done with the branches of a business. Every owner holds all of them today; they are apart for the day
/// somebody runs only one branch.
/// </summary>
internal static class BranchPermissions
{
    public const string View = "branches.branch.view";
    public const string Edit = "branches.branch.edit";

    /// <summary>Creates one, deletes it before it ever worked and puts it in service.</summary>
    public const string Create = "branches.branch.create";

    /// <summary>
    /// Moves one that is in service, makes a food truck of one or the other way round, and makes a hidden address
    /// public.
    /// </summary>
    public const string Relocate = "branches.branch.relocate";

    /// <summary>Closes one for good, now or after a last day, and opens it again.</summary>
    public const string Close = "branches.branch.close";

    /// <summary>Its hours, its dates and when its day of work ends.</summary>
    public const string EditSchedule = "branches.schedule.edit";

    /// <summary>Pauses one, opens it outside its hours, and ends either.</summary>
    public const string PauseSchedule = "branches.schedule.pause";

    /// <summary>All of them, in the order they are told.</summary>
    public static IReadOnlyList<string> All { get; } =
    [Close, Create, Edit, Relocate, View, EditSchedule, PauseSchedule];
}
