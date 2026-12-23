using System.Reflection;
using Frappe.Platform.Application.Abstractions.Auditing;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// What the audit calls things. The name of an action, <c>widgets.archive_widget</c>. It is of the operation and not of its permission, which two
/// operations may share.
/// </summary>
internal static class AuditActions
{
    public static string NameOf(string? module, Type message)
    {
        // The arity of a generic message is no part of what it is called.
        var name = message.GetCustomAttribute<AuditedAttribute>()?.Name ?? Naming.SnakeCase(message.Name.Split('`')[0]);
        return $"{module ?? PlatformSchema.Name}.{name}";
    }

    /// <summary>What it calls a kind of thing: <c>widgets.widget</c>.</summary>
    public static string TypeNameOf(string? module, string kind) =>
        $"{module ?? PlatformSchema.Name}.{Naming.SnakeCase(kind)}";
}
