using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Frappe.Platform.Analyzers;

/// <summary>Every command and query declares exactly one authorization policy.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PolicyAnalyzer : FrappeAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [Descriptors.PolicyCount, Descriptors.StepUpOffTheMessage];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var command = start.Compilation.GetTypeByMetadataName(KnownTypes.Command);
        var query = start.Compilation.GetTypeByMetadataName(KnownTypes.Query);
        var policy = start.Compilation.GetTypeByMetadataName(KnownTypes.Policy);
        var stepUp = start.Compilation.GetTypeByMetadataName(KnownTypes.StepUp);
        if (policy is null || (command is null && query is null))
            return;

        start.RegisterSymbolAction(
            symbolContext =>
            {
                var type = (INamedTypeSymbol)symbolContext.Symbol;
                var isMessage =
                    type.TypeKind != TypeKind.Interface
                    && !type.IsAbstract
                    && (type.Implements(command) || type.Implements(query));
                if (!isMessage)
                {
                    if (type.GetAttributes().Any(attribute => attribute.AttributeClass.Is(stepUp)))
                    {
                        symbolContext.ReportDiagnostic(
                            Diagnostic.Create(Descriptors.StepUpOffTheMessage, type.Locations[0], type.Name)
                        );
                    }

                    return;
                }

                var policies = type.GetAttributes().Count(attribute => attribute.AttributeClass.InheritsFrom(policy));
                if (policies != 1)
                {
                    symbolContext.ReportDiagnostic(
                        Diagnostic.Create(Descriptors.PolicyCount, type.Locations[0], type.Name, policies)
                    );
                }
            },
            SymbolKind.NamedType
        );
    }
}
