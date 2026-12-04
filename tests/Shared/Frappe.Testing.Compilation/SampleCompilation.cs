using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Frappe.Testing.Compilation;

/// <summary>Compiles C# sample source in memory against the assemblies of the running test application.</summary>
public static class SampleCompilation
{
    /// <summary>Every assembly the running test application can load: the framework, ASP.NET Core and the application's own.</summary>
    public static ImmutableArray<MetadataReference> RunningReferences { get; } =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)),
    ];

    /// <summary>
    /// Compiles <paramref name="files"/>, each at the path given with it, into the library <paramref name="assemblyName"/> over
    /// <see cref="RunningReferences"/> and <paramref name="references"/>. The sample must compile, so a case cannot pass by accident.
    /// </summary>
    public static CSharpCompilation Compile(
        string assemblyName, IEnumerable<MetadataReference> references, params (string Path, string Source)[] files)
    {
        var compilation = CSharpCompilation.Create(
            assemblyName,
            files.Select(file => CSharpSyntaxTree.ParseText(file.Source, path: file.Path)),
            RunningReferences.Concat(references),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length > 0)
        {
            throw new InvalidOperationException("The sample does not compile: " + string.Join("; ", errors.Select(e => e.ToString())));
        }

        return compilation;
    }

    /// <summary>
    /// Compiles <paramref name="sources"/> like <see cref="Compile"/> and emits the library, returned as a metadata reference to its
    /// image, as a built assembly would be referenced.
    /// </summary>
    public static MetadataReference Emit(string assemblyName, IEnumerable<MetadataReference> references, params string[] sources)
    {
        var compilation = Compile(assemblyName, references, [.. sources.Select((source, index) => ($"{assemblyName}{index}.cs", source))]);
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        if (!emitted.Success)
        {
            throw new InvalidOperationException("The sample does not emit: " + string.Join("; ", emitted.Diagnostics));
        }

        return MetadataReference.CreateFromImage(image.ToArray());
    }
}
