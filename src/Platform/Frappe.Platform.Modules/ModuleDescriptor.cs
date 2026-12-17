using System.Reflection;

namespace Frappe.Platform.Modules;

/// <summary>A module loaded into the host.</summary>
/// <param name="Name">The module's name.</param>
/// <param name="Assemblies">The module's assemblies.</param>
public sealed record ModuleDescriptor(string Name, IReadOnlyList<Assembly> Assemblies);
