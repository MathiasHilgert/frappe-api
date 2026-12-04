using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Frappe.Architecture.Tests;

/// <summary>One module as its built assemblies (<c>Frappe.&lt;Name&gt;</c> and every <c>Frappe.&lt;Name&gt;.*</c>), read as metadata.</summary>
/// <param name="Name">The module's name: the directory under <c>src/Modules</c> and the second part of its assemblies' names.</param>
/// <param name="Assemblies">The module's assemblies.</param>
internal sealed record LoadedModule(string Name, ImmutableArray<IAssemblySymbol> Assemblies)
{
    /// <summary>The module an assembly belongs to by its name (<c>Orders</c> for <c>Frappe.Orders.Api</c>), or null for none.</summary>
    public static string? NameOf(string assemblyName)
    {
        var parts = assemblyName.Split('.');
        return parts is ["Frappe", var module, ..] ? module : null;
    }
}
