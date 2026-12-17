using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// A metric label names a property of its domain event with a bounded set of values: an enum or a bool, and
/// never an id. Tenants, users and other unbounded values belong on traces and logs.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MetricLabelAnalyzer : FrappeAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [Descriptors.UnboundedMetricLabel];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var metric = start.Compilation.GetTypeByMetadataName(KnownTypes.Metric);
        if (metric is null)
            return;

        start.RegisterSymbolAction(
            symbolContext =>
            {
                var type = (INamedTypeSymbol)symbolContext.Symbol;
                foreach (var attribute in type.GetAttributes().Where(candidate => candidate.AttributeClass.Is(metric)))
                {
                    var labels = attribute
                        .NamedArguments.FirstOrDefault(argument =>
                            string.Equals(argument.Key, "Labels", StringComparison.Ordinal)
                        )
                        .Value;
                    if (labels.Kind != TypedConstantKind.Array || labels.IsNull)
                        continue;

                    foreach (var label in labels.Values.Select(value => value.Value as string))
                    {
                        var problem = ProblemWith(type, label);
                        if (problem is not null)
                        {
                            symbolContext.ReportDiagnostic(
                                Diagnostic.Create(
                                    Descriptors.UnboundedMetricLabel,
                                    attribute.LocationOf(type),
                                    label ?? "(null)",
                                    problem
                                )
                            );
                        }
                    }
                }
            },
            SymbolKind.NamedType
        );
    }

    private static string? ProblemWith(INamedTypeSymbol type, string? label)
    {
        if (label is null || label.Length == 0)
            return "is empty";

        if (label.EndsWith("Id", StringComparison.Ordinal) || label.EndsWith("_id", StringComparison.Ordinal))
            return "is an id, which is unbounded; ids belong on traces and logs";

        var property = type.GetMembers(label).OfType<IPropertySymbol>().FirstOrDefault();
        if (property is null)
            return "does not name a property of the event";

        return IsBounded(property.Type) ? null : "has an unbounded type; only enum and bool properties can be labels";
    }

    private static bool IsBounded(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
            type = nullable.TypeArguments[0];

        return type.TypeKind == TypeKind.Enum || type.SpecialType == SpecialType.System_Boolean;
    }
}
