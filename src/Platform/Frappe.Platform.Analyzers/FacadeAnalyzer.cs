using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// A facade is how another module reads. One that returned nothing could only be there to change something, and a
/// synchronous change in another module can commit there and fail here.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FacadeAnalyzer : FrappeAnalyzer
{
    private const string Suffix = "Facade";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [Descriptors.FacadeWithoutData];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var compilation = start.Compilation;
        var resultOfT = compilation.GetTypeByMetadataName(KnownTypes.ResultOfT);
        var task = compilation.GetTypeByMetadataName(KnownTypes.Task);
        var valueTask = compilation.GetTypeByMetadataName(KnownTypes.ValueTask);

        start.RegisterSymbolAction(
            context =>
            {
                var type = (INamedTypeSymbol)context.Symbol;
                if (type.TypeKind != TypeKind.Interface || !type.Name.EndsWith(Suffix, StringComparison.Ordinal))
                    return;

                foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
                {
                    if (!ReturnsData(method.ReturnType))
                        context.ReportDiagnostic(
                            Diagnostic.Create(
                                Descriptors.FacadeWithoutData,
                                method.Locations[0],
                                type.Name,
                                method.Name
                            )
                        );
                }
            },
            SymbolKind.NamedType
        );

        bool ReturnsData(ITypeSymbol type)
        {
            if (type is not INamedTypeSymbol named)
                return false;

            var definition = named.OriginalDefinition;
            return definition.Is(resultOfT)
                || ((definition.Is(task) || definition.Is(valueTask)) && ReturnsData(named.TypeArguments[0]));
        }
    }
}
