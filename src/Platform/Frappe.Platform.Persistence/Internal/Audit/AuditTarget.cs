namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>Something an entry of the audit is about.</summary>
/// <param name="Type">What kind of thing: <c>widgets.widget</c>.</param>
/// <param name="Id">Which one.</param>
/// <param name="Name">What a person called it that day; none when it has no name, or a personal one.</param>
/// <param name="Change">What happened to it: one of the constants, or none when the entry is only about it.</param>
/// <param name="Fields">Its fields, as JSON.</param>
internal sealed record AuditTarget(string Type, string Id, string? Name, string? Change, string? Fields)
{
    public const string Created = "created";
    public const string Changed = "changed";
    public const string Deleted = "deleted";
}
