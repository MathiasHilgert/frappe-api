using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Frappe.Analyzers;

/// <summary>
/// FRP004 (CQRS-02): a handler is a top-level, non-generic, internal sealed class named <c>&lt;Message&gt;Handler</c> after the one
/// record message it handles, declared in a <c>Frappe.&lt;M&gt;.Application</c> assembly.
/// </summary>
/// <remarks>
/// A handler is any type that implements a handler port of Frappe.UseCases. Test code (the build property FrappeTestCode) is exempt,
/// so a fake handler in a test project builds.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HandlerShapeAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = new(
        "FRP004",
        "CQRS-02: a handler is an internal sealed class named after its message, in an Application assembly",
        "CQRS-02: the handler {0} {1}",
        "Design",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A handler is a top-level, non-generic, internal sealed class named <Message>Handler that implements exactly one " +
                     "handler port for a record message, in a Frappe.<M>.Application assembly; the generated registration takes only " +
                     "those (CQRS-02).");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (FrappeBuild.IsTestCode(start.Options.AnalyzerConfigOptionsProvider.GlobalOptions))
            {
                return;
            }

            var inApplication = FrappeBuild.ApplicationModuleOf(start.Compilation.AssemblyName) is not null;
            start.RegisterSymbolAction(symbol => AnalyzeType(symbol, inApplication), SymbolKind.NamedType);
        });
    }

    private static void AnalyzeType(SymbolAnalysisContext context, bool inApplication)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        var ports = HandlerShape.PortsOf(type);
        if (ports.IsEmpty)
        {
            return;
        }

        var flaw = HandlerShape.FlawOf(type, ports) ?? (inApplication ? null : "is declared outside a Frappe.<M>.Application assembly");
        if (flaw is not null)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, type.Locations[0], type.Name, flaw));
        }
    }
}
