namespace Frappe.Branches.Domain.Schedules;

/// <summary>What is done when a branch already has something on the days that are loaded.</summary>
internal enum Loading
{
    /// <summary>It is left as it is, and said.</summary>
    LeavesWhatThereIs = 0,

    /// <summary>The new one takes its place on those days.</summary>
    Replaces = 1,
}
