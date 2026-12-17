using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Frappe.Platform.Analyzers.Tests;

/// <summary>
/// Compiles a source text against the running runtime and the platform building blocks, then runs one analyzer.
/// A source that does not compile fails the test, so a diagnostic is never missed because of a typo.
/// </summary>
internal static class AnalyzerRunner
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using Frappe.Platform.Application.Abstractions;
        using Frappe.Platform.Application.Abstractions.Authorization;
        using Frappe.Platform.Contracts;
        using Frappe.Platform.Domain;
        using Frappe.Platform.Primitives;

        """;

    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    public static async Task<IReadOnlyList<string>> RunAsync<TAnalyzer>(
        string source,
        string assemblyName = "Frappe.Samples.Application"
    )
        where TAnalyzer : DiagnosticAnalyzer, new()
    {
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(Usings + source)],
            References,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable
            )
        );

        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        if (errors.Any())
            throw new InvalidOperationException($"The test source does not compile: {string.Join("; ", errors)}");

        var diagnostics = await compilation.WithAnalyzers([new TAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        return
        [
            .. diagnostics
                .OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
                .Select(diagnostic => diagnostic.Id),
        ];
    }
}
