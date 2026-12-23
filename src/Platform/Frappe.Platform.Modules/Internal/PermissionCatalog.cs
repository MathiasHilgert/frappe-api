using System.Reflection;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Modules.Internal;

/// <summary>
/// The permissions the messages of the loaded modules ask for, whole or for a part of what they answer, and those that show
/// what the audit kept of an aggregate. Several may share one name.
/// </summary>
internal sealed class PermissionCatalog(IEnumerable<ModuleDescriptor> modules) : IPermissionCatalog
{
    public IReadOnlyList<PermissionDescriptor> Permissions { get; } =
    [
        .. modules
            .SelectMany(module => module.Assemblies)
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(NamesOf)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Select(Describe),
    ];

    private static IEnumerable<string> NamesOf(Type type)
    {
        if (type.GetCustomAttribute<PermissionAttribute>(inherit: false) is { } asked)
            yield return asked.Name;

        foreach (var also in type.GetCustomAttributes<AlsoAsksAttribute>(inherit: false))
            yield return also.Name;

        if (type.GetCustomAttribute<AuditReadByAttribute>(inherit: false) is { } audit)
            yield return audit.Permission;
    }

    private static PermissionDescriptor Describe(string name) =>
        name.Split('.') is [var module, var entity, var verb]
            ? new(name, module, entity, verb)
            : throw new InvalidOperationException($"The permission '{name}' is not written as module.entity.verb.");
}
