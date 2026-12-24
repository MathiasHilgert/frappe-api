namespace Frappe.Audit.Application.Entries;

/// <summary>What somebody who reads the audit may see of it, from the least.</summary>
internal static class EntryPermissions
{
    /// <summary>Who changed what and when, and how it ended.</summary>
    public const string View = "audit.entry.view";

    /// <summary>
    /// From what to what, and why. Each kind of thing asks for the permission that shows it too, and what is of nobody is
    /// shown to nobody.
    /// </summary>
    public const string ViewChanges = "audit.entry.view_changes";

    /// <summary>Who looked at something delicate, came in, or was refused.</summary>
    public const string ViewAccess = "audit.entry.view_access";
}
