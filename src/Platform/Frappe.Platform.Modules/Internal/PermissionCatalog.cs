using System.Reflection;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Platform.Modules.Internal;

/// <summary>The permissions the messages of the loaded modules ask for. Several messages may share one name.</summary>
internal sealed class PermissionCatalog(IEnumerable<ModuleDescriptor> modules) : IPermissionCatalog
{
    public IReadOnlyList<PermissionDescriptor> Permissions { get; } =
    [
        .. modules
            .SelectMany(module => module.Assemblies)
            .SelectMany(assembly => assembly.GetTypes())
            .Select(type => type.GetCustomAttribute<PermissionAttribute>(inherit: false)?.Name)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Select(Describe),
    ];

    private static PermissionDescriptor Describe(string name) =>
        name.Split('.') is [var module, var entity, var verb]
            ? new(name, module, entity, verb)
            : throw new InvalidOperationException($"The permission '{name}' is not written as module.entity.verb.");
}
