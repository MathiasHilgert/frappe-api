namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>
/// Says how the audit calls a command. With none it is the module and the class, <c>widgets.archive_widget</c>; the one
/// of a class that is renamed stays with this, so the history of before and after is of the same action.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class AuditedAttribute : Attribute
{
    /// <summary>The action, without the module: <c>archive_widget</c>.</summary>
    public string? Name { get; init; }
}
