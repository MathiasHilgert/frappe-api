using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// A <c>[System]</c> message is authorized by where it comes from, so no endpoint may inject the handler of one.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SystemMessageAnalyzer : FrappeAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [Descriptors.SystemMessageOverHttp];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var compilation = start.Compilation;
        var endpoint = compilation.GetTypeByMetadataName(KnownTypes.Endpoint);
        var system = compilation.GetTypeByMetadataName(KnownTypes.System);
        var command = compilation.GetTypeByMetadataName(KnownTypes.CommandHandler);
        var query = compilation.GetTypeByMetadataName(KnownTypes.QueryHandler);
        if (endpoint is null || system is null)
            return;

        start.RegisterSymbolAction(
            context =>
            {
                var method = (IMethodSymbol)context.Symbol;
                if (IsEndpoint(method.ContainingType))
                    Check(method.Parameters, context.ReportDiagnostic);
            },
            SymbolKind.Method
        );
        start.RegisterOperationAction(
            context =>
            {
                if (IsEndpoint(context.ContainingSymbol.ContainingType))
                    Check(((IAnonymousFunctionOperation)context.Operation).Symbol.Parameters, context.ReportDiagnostic);
            },
            OperationKind.AnonymousFunction
        );

        bool IsEndpoint(INamedTypeSymbol? type)
        {
            for (var current = type; current is not null; current = current.ContainingType)
            {
                if (current.AllInterfaces.Any(contract => contract.Is(endpoint)))
                    return true;
            }

            return false;
        }

        void Check(ImmutableArray<IParameterSymbol> parameters, Action<Diagnostic> report)
        {
            foreach (var parameter in parameters)
            {
                if (
                    parameter.Type is INamedTypeSymbol { TypeArguments.Length: 2 } handler
                    && (handler.OriginalDefinition.Is(command) || handler.OriginalDefinition.Is(query))
                    && handler.TypeArguments[0].HasAttribute(system)
                )
                    report(
                        Diagnostic.Create(
                            Descriptors.SystemMessageOverHttp,
                            parameter.Locations[0],
                            handler.TypeArguments[0].Name
                        )
                    );
            }
        }
    }
}
