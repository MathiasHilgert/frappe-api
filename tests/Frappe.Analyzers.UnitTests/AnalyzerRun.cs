using System.Collections.Immutable;
using Frappe.Testing.Compilation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Frappe.Analyzers.UnitTests;

/// <summary>Runs one analyzer on C# source compiled in memory and returns what it reports.</summary>
internal static class AnalyzerRun
{
    /// <summary>
    /// The analyzer's diagnostics on <paramref name="sources"/>. The source must compile and the analyzer must not throw, so a
    /// case without diagnostics cannot pass by accident.
    /// </summary>
    public static Task<ImmutableArray<Diagnostic>> DiagnosticsOf(DiagnosticAnalyzer analyzer, params string[] sources) =>
        DiagnosticsAt(analyzer, [.. sources.Select((source, index) => ($"Sample{index}.cs", source))]);

    /// <summary>
    /// Like <see cref="DiagnosticsOf"/>, but each source is compiled at the file path given with it, for rules that read where a file lives.
    /// </summary>
    public static Task<ImmutableArray<Diagnostic>> DiagnosticsAt(DiagnosticAnalyzer analyzer, params (string Path, string Source)[] files) =>
        Analyze(analyzer, SampleCompilation.Compile("Sample", [], files), testCode: false);

    /// <summary>
    /// Like <see cref="DiagnosticsOf(DiagnosticAnalyzer, string[])"/>, but compiled into the assembly <paramref name="assemblyName"/>, in
    /// test code (the build property FrappeTestCode) when <paramref name="testCode"/> is set, for rules that read either.
    /// </summary>
    public static Task<ImmutableArray<Diagnostic>> DiagnosticsIn(
        DiagnosticAnalyzer analyzer, string assemblyName, bool testCode, params string[] sources) =>
        Analyze(
            analyzer,
            SampleCompilation.Compile(assemblyName, [], [.. sources.Select((source, index) => ($"Sample{index}.cs", source))]),
            testCode);

    private static async Task<ImmutableArray<Diagnostic>> Analyze(DiagnosticAnalyzer analyzer, Compilation compilation, bool testCode)
    {
        var options = new CompilationWithAnalyzersOptions(
            new AnalyzerOptions([], new BuildProperties(testCode)),
            onAnalyzerException: null,
            concurrentAnalysis: false,
            logAnalyzerExecutionTime: false,
            reportSuppressedDiagnostics: false);
        var diagnostics = await compilation.WithAnalyzers([analyzer], options).GetAllDiagnosticsAsync();

        var crashes = diagnostics.Where(diagnostic => diagnostic.Id == "AD0001").ToArray();
        if (crashes.Length > 0)
        {
            throw new InvalidOperationException("The analyzer threw: " + string.Join("; ", crashes.Select(c => c.ToString())));
        }

        return [.. diagnostics.Where(diagnostic => analyzer.SupportedDiagnostics.Any(d => d.Id == diagnostic.Id))];
    }
}
