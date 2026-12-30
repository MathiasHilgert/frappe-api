using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// Everything stored or sent on the wire is named by hand with the <c>module.entity.name</c> grammar, and its
/// first segment is the declaring module: permissions, events, asynchronous commands, metrics and error codes.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ContractNameAnalyzer : FrappeAnalyzer
{
    private static readonly Regex Grammar = new(
        @"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*){2}$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        TimeSpan.FromSeconds(1)
    );

    private static readonly ImmutableHashSet<string> ErrorFactories = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "Validation",
        "NotFound",
        "Conflict",
        "BusinessRule",
        "Unavailable",
        "TooSoon",
        "Forbidden"
    );

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [Descriptors.ContractNameGrammar, Descriptors.ContractNameModule];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var compilation = start.Compilation;
        var module = ModuleOf(compilation.AssemblyName);
        var named = new (INamedTypeSymbol? Attribute, string Kind)[]
        {
            (compilation.GetTypeByMetadataName(KnownTypes.Permission), "permission name"),
            (compilation.GetTypeByMetadataName(KnownTypes.Event), "event name"),
            (compilation.GetTypeByMetadataName(KnownTypes.IntegrationCommand), "command name"),
            (compilation.GetTypeByMetadataName(KnownTypes.Metric), "metric name"),
        };

        start.RegisterSymbolAction(
            symbolContext => CheckAttributes(symbolContext, named, module),
            SymbolKind.NamedType
        );

        var error = compilation.GetTypeByMetadataName(KnownTypes.Error);
        if (error is not null)
        {
            start.RegisterOperationAction(
                operationContext => CheckErrorCode(operationContext, error, module),
                OperationKind.Invocation
            );
        }
    }

    private static void CheckAttributes(
        SymbolAnalysisContext context,
        (INamedTypeSymbol? Attribute, string Kind)[] named,
        string? module
    )
    {
        foreach (var attribute in context.Symbol.GetAttributes())
        {
            var kind = named.FirstOrDefault(entry => attribute.AttributeClass.Is(entry.Attribute)).Kind;
            if (kind is null || attribute.ConstructorArguments.Length == 0)
                continue;

            var name = attribute.ConstructorArguments[0].Value as string;
            Check(context.ReportDiagnostic, name, kind, module, attribute.LocationOf(context.Symbol));
        }
    }

    private static void CheckErrorCode(OperationAnalysisContext context, INamedTypeSymbol error, string? module)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!method.ContainingType.Is(error) || !ErrorFactories.Contains(method.Name))
            return;

        var code = invocation.Arguments.FirstOrDefault(argument =>
            string.Equals(argument.Parameter?.Name, "code", StringComparison.Ordinal)
        );
        if (code is null)
            return;

        var value = code.Value.ConstantValue;
        var name = value.HasValue ? value.Value as string : null;
        Check(context.ReportDiagnostic, name, "error code", module, code.Syntax.GetLocation());
    }

    private static void Check(Action<Diagnostic> report, string? name, string kind, string? module, Location location)
    {
        if (name is null || !Grammar.IsMatch(name))
        {
            report(Diagnostic.Create(Descriptors.ContractNameGrammar, location, name ?? "(not a constant)", kind));
            return;
        }

        if (module is not null && !name.StartsWith(module + ".", StringComparison.Ordinal))
            report(Diagnostic.Create(Descriptors.ContractNameModule, location, name, kind, module));
    }

    /// <summary>
    /// The module of <c>Frappe.&lt;Module&gt;.&lt;Layer&gt;</c>, lower-cased; platform assemblies belong to
    /// <c>platform</c>.
    /// </summary>
    [SuppressMessage(
        "Globalization",
        "CA1308:Normalize strings to uppercase",
        Justification = "Contract names are lower-case by grammar, so the module is compared in lower case."
    )]
    private static string? ModuleOf(string? assemblyName)
    {
        var segments = (assemblyName ?? string.Empty).Split('.');
        return segments.Length >= 3 && string.Equals(segments[0], "Frappe", StringComparison.Ordinal)
            ? segments[1].ToLowerInvariant()
            : null;
    }
}
