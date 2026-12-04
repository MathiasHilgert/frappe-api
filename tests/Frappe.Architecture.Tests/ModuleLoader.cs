using Frappe.Testing.Compilation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Frappe.Architecture.Tests;

/// <summary>Reads built assemblies as metadata, never as source, and groups them by module.</summary>
internal static class ModuleLoader
{
    /// <summary>The modules made of the assemblies named <paramref name="assemblyNames"/> that the running test application loads.</summary>
    public static List<LoadedModule> FromRunningApplication(IEnumerable<string> assemblyNames)
    {
        var running = SampleCompilation.RunningReferences.OfType<PortableExecutableReference>()
            .ToDictionary(reference => Path.GetFileNameWithoutExtension(reference.FilePath)!, StringComparer.Ordinal);
        var references = assemblyNames.Select(name => running.TryGetValue(name, out var reference)
            ? (MetadataReference)reference
            : throw new InvalidOperationException($"The assembly {name} is not built into the architecture tests; reference its project."));
        return Load(SampleCompilation.RunningReferences, [.. references]);
    }

    /// <summary>The modules made of assembly images compiled in memory, as a host would reference them once built.</summary>
    public static List<LoadedModule> FromImages(params MetadataReference[] images) =>
        Load([.. SampleCompilation.RunningReferences, .. images], images);

    private static List<LoadedModule> Load(IEnumerable<MetadataReference> available, IReadOnlyList<MetadataReference> modules)
    {
        var compilation = CSharpCompilation.Create("Frappe.Architecture.Run", references: available);
        var assemblies = modules.Select(reference => compilation.GetAssemblyOrModuleSymbol(reference) as IAssemblySymbol
            ?? throw new InvalidOperationException($"{reference.Display} is not an assembly."));
        return [.. assemblies
            .GroupBy(assembly => LoadedModule.NameOf(assembly.Name)
                ?? throw new InvalidOperationException($"{assembly.Name} is not named Frappe.<Module>[.<Part>]."), StringComparer.Ordinal)
            .Select(module => new LoadedModule(module.Key, [.. module]))];
    }
}
