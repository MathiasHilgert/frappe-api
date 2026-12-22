using System.Reflection;
using Frappe.Platform.Application.Abstractions.Auditing;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// The name of an action, <c>widgets.archive_widget</c>. It is of the operation and not of its permission, which two
/// operations may share.
/// </summary>
internal static class AuditActions
{
    public static string NameOf(string? module, Type message)
    {
        // The arity of a generic message is no part of what it is called.
        var name = message.GetCustomAttribute<AuditedAttribute>()?.Name ?? Naming.SnakeCase(message.Name.Split('`')[0]);
        return $"{module ?? "platform"}.{name}";
    }
}
