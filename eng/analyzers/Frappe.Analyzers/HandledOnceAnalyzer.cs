using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Frappe.Analyzers;

/// <summary>FRP005 (CQRS-03): every message has exactly one handler in its assembly.</summary>
/// <remarks>
/// A message is a concrete type that implements a message marker of Frappe.UseCases; its handlers are the concrete classes of the same
/// assembly that implement a handler port for it (for a generic message, for any of its constructions), whatever their shape (FRP004
/// reports the shape). Test code (the build property FrappeTestCode) is exempt.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HandledOnceAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = new(
        "FRP005",
        "CQRS-03: every message has exactly one handler in its assembly",
        "CQRS-03: {0} has {1} handlers in its assembly ({2}); a message has exactly one",
        "Design",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A message without a handler fails only when it is sent, and a second handler makes which one runs depend on " +
                     "registration order (CQRS-03).",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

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

            var messages = new ConcurrentBag<INamedTypeSymbol>();
            var handlers = new ConcurrentBag<(ITypeSymbol Message, string Handler)>();
            start.RegisterSymbolAction(symbol => Collect((INamedTypeSymbol)symbol.Symbol, messages, handlers), SymbolKind.NamedType);
            start.RegisterCompilationEndAction(end => Report(end, messages, handlers));
        });
    }

    private static void Collect(
        INamedTypeSymbol type, ConcurrentBag<INamedTypeSymbol> messages, ConcurrentBag<(ITypeSymbol Message, string Handler)> handlers)
    {
        if (HandlerShape.IsMessage(type))
        {
            messages.Add(type);
        }

        if (type.TypeKind != TypeKind.Class || type.IsAbstract)
        {
            return;
        }

        foreach (var port in HandlerShape.PortsOf(type))
        {
            handlers.Add((HandlerShape.MessageOf(port), type.Name));
        }
    }

    private static void Report(
        CompilationAnalysisContext context,
        ConcurrentBag<INamedTypeSymbol> messages,
        ConcurrentBag<(ITypeSymbol Message, string Handler)> handlers)
    {
        foreach (var message in messages)
        {
            var names = handlers
                .Where(handler => SymbolEqualityComparer.Default.Equals(handler.Message.OriginalDefinition, message))
                .Select(handler => handler.Handler)
                .OrderBy(name => name, System.StringComparer.Ordinal)
                .ToArray();
            if (names.Length != 1)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Rule, message.Locations[0], message.Name, names.Length, names.Length == 0 ? "none" : string.Join(", ", names)));
            }
        }
    }
}
