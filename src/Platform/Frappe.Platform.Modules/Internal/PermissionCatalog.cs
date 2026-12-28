using System.Reflection;
using Frappe.Platform.Application.Abstractions;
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
            .GroupBy(asked => asked.Name, asked => asked.IsToLook, StringComparer.Ordinal)
            .OrderBy(asked => asked.Key, StringComparer.Ordinal)
            .Select(asked => Describe(asked.Key, asked.Contains(true))),
    ];

    private static IEnumerable<(string Name, bool IsToLook)> NamesOf(Type type)
    {
        var isQuery = type.GetInterfaces()
            .Any(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IQuery<>));
        if (type.GetCustomAttribute<PermissionAttribute>(inherit: false) is { } asked)
            yield return (asked.Name, isQuery);

        foreach (var also in type.GetCustomAttributes<AlsoAsksAttribute>(inherit: false))
            yield return (also.Name, isQuery);

        if (type.GetCustomAttribute<AuditReadByAttribute>(inherit: false) is { } audit)
            yield return (audit.Permission, true);
    }

    private static PermissionDescriptor Describe(string name, bool isToLook) =>
        name.Split('.') is [var module, var entity, var verb]
            ? new(name, module, entity, verb, isToLook)
            : throw new InvalidOperationException($"The permission '{name}' is not written as module.entity.verb.");
}
