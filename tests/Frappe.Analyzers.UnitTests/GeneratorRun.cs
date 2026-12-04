using Frappe.Testing.Compilation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Frappe.Analyzers.UnitTests;

/// <summary>Runs one source generator on C# source compiled in memory and returns what it adds.</summary>
internal static class GeneratorRun
{
    /// <summary>
    /// Runs <paramref name="generator"/> on <paramref name="sources"/> compiled into <paramref name="assemblyName"/>, in test code when
    /// <paramref name="testCode"/> is set. The source must compile and the generator must not throw.
    /// </summary>
    public static GeneratorOutput Run(IIncrementalGenerator generator, string assemblyName, bool testCode, params string[] sources)
    {
        var compilation = SampleCompilation.Compile(
            assemblyName, [], [.. sources.Select((source, index) => ($"Sample{index}.cs", source))]);
        var driver = CSharpGeneratorDriver.Create(
            [generator.AsSourceGenerator()],
            optionsProvider: new BuildProperties(testCode),
            parseOptions: (CSharpParseOptions)compilation.SyntaxTrees.First().Options,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

        var first = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        var second = first.RunGenerators(compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(
            "internal static class Unrelated;", (CSharpParseOptions)compilation.SyntaxTrees.First().Options, "Unrelated.cs")));

        var result = first.GetRunResult().Results.Single();
        if (result.Exception is not null)
        {
            throw new InvalidOperationException("The generator threw.", result.Exception);
        }

        return new GeneratorOutput(
            [.. result.GeneratedSources.Select(source => source.SourceText.ToString())],
            result.Diagnostics,
            [.. output.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)],
            [.. second.GetRunResult().Results.Single().TrackedOutputSteps.SelectMany(step => step.Value)
                .SelectMany(run => run.Outputs).Select(step => step.Reason)]);
    }
}
