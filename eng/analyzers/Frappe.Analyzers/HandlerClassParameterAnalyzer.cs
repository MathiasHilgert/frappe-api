using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Frappe.Analyzers;

/// <summary>
/// FRP008 (CQRS-13): in an assembly whose name ends with <c>.Api</c>, no parameter of a method, lambda or local function is typed as a
/// class that implements a handler port, nor wraps one as array element or type argument at any depth; it takes the port.
/// </summary>
/// <remarks>Test code (the build property FrappeTestCode) is exempt.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HandlerClassParameterAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = new(
        "FRP008",
        "CQRS-13: an Api parameter is never a handler class",
        "CQRS-13: the parameter {0} is typed as the handler class {1}; take its port",
        "Design",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "An endpoint takes the handler port, never the handler class: the class is registered only under its port, so " +
                     "asking for the class fails at the first request (CQRS-13).");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (!FrappeBuild.IsApi(start.Compilation.AssemblyName)
                || FrappeBuild.IsTestCode(start.Options.AnalyzerConfigOptionsProvider.GlobalOptions))
            {
                return;
            }

            start.RegisterSyntaxNodeAction(AnalyzeParameter, SyntaxKind.Parameter);
        });
    }

    private static void AnalyzeParameter(SyntaxNodeAnalysisContext context)
    {
        var parameter = context.SemanticModel.GetDeclaredSymbol((ParameterSyntax)context.Node, context.CancellationToken);
        if (parameter is not null && HandlerClassIn(parameter.Type) is { } type)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, context.Node.GetLocation(), parameter.Name, type.Name));
        }
    }

    /// <summary>The handler class <paramref name="type"/> is, or holds as array element or type argument at any depth; null if none.</summary>
    private static INamedTypeSymbol? HandlerClassIn(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => HandlerClassIn(array.ElementType),
        INamedTypeSymbol { TypeKind: TypeKind.Class } named when !HandlerShape.PortsOf(named).IsEmpty => named,
        INamedTypeSymbol named => named.TypeArguments.Select(HandlerClassIn).FirstOrDefault(found => found is not null),
        _ => null,
    };
}
