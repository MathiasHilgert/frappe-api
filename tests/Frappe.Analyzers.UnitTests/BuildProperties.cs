using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Frappe.Analyzers.UnitTests;

/// <summary>
/// The MSBuild properties Directory.Build.props hands to the compiler (CompilerVisibleProperty), as the compiler shows them to an
/// analyzer or a generator: <c>build_property.FrappeTestCode</c>.
/// </summary>
internal sealed class BuildProperties(bool testCode) : AnalyzerConfigOptionsProvider
{
    private readonly Options _global = new(ImmutableDictionary<string, string>.Empty
        .Add("build_property.FrappeTestCode", testCode ? "true" : "false"));

    public override AnalyzerConfigOptions GlobalOptions => _global;

    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => Options.Empty;

    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => Options.Empty;

    private sealed class Options(ImmutableDictionary<string, string> values) : AnalyzerConfigOptions
    {
        public static Options Empty { get; } = new([]);

        public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value) => values.TryGetValue(key, out value);
    }
}
