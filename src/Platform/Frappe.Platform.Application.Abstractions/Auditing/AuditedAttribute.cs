namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>
/// What the audit cannot tell by itself of an operation. A command needs none: every change is recorded. A query that
/// carries it is a delicate read: who asked is recorded before the answer leaves, and without that there is no answer.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class AuditedAttribute : Attribute
{
    /// <summary>
    /// The action, without the module: <c>archive_widget</c>. With none it is the class; one that is renamed stays with
    /// this, so the history of before and after is of the same action.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>What it is taken for.</summary>
    public AuditKind Kind { get; init; }
}
