using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Frappe.Analyzers;

/// <summary>
/// FRP006 (CQRS-09): a query never answers a collection: the <c>TResult</c> of <c>IQuery&lt;TResult&gt;</c> is
/// neither an array nor a type that implements <c>IEnumerable&lt;T&gt;</c>, <c>string</c> excepted.
/// </summary>
/// <remarks>Test code (the build property FrappeTestCode) is exempt.</remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NamedQueryResultAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = new(
        "FRP006",
        "CQRS-09: a query never answers a collection",
        "CQRS-09: the query {0} answers the collection {1}; a query never answers a collection: answer a named type that holds it",
        "Design",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A query never answers a collection (IQuery<OrderList>, not IQuery<IReadOnlyList<OrderSummary>>), so the answer can " +
                     "grow without changing its type (CQRS-09).");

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

            start.RegisterSymbolAction(AnalyzeType, SymbolKind.NamedType);
        });
    }

    private static void AnalyzeType(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;

        // A marker the base type already declares with these type arguments is reported on the base, so each type is reported once;
        // a generic base declares it only with its own type parameters, so the type that fills them in is the one reported.
        var inherited = type.BaseType?.OriginalDefinition.AllInterfaces ?? [];
        foreach (var result in type.AllInterfaces
                     .Where(contract => !inherited.Contains(contract, SymbolEqualityComparer.Default))
                     .Select(HandlerShape.QueryResultOf)
                     .Where(result => result is not null && IsCollection(result)))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, type.Locations[0], type.Name, result!.ToDisplayString()));
        }
    }

    private static bool IsCollection(ITypeSymbol type) =>
        type is IArrayTypeSymbol
        || (type.SpecialType != SpecialType.System_String
            && (IsEnumerableOfT(type) || type.AllInterfaces.Any(IsEnumerableOfT)));

    private static bool IsEnumerableOfT(ITypeSymbol type) =>
        type.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T;
}
