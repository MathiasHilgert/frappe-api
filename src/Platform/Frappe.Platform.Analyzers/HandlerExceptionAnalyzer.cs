using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// An expected failure is a returned <c>Error</c>. An exception means a bug or an outage: the platform retries it
/// and answers 500, which is wrong for a business rule.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HandlerExceptionAnalyzer : FrappeAnalyzer
{
    private const string ApplicationSuffix = ".Application";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Descriptors.HandlerThrows];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var command = start.Compilation.GetTypeByMetadataName(KnownTypes.CommandHandler);
        var query = start.Compilation.GetTypeByMetadataName(KnownTypes.QueryHandler);
        var assembly = start.Compilation.AssemblyName ?? string.Empty;
        if (!assembly.EndsWith(ApplicationSuffix, StringComparison.Ordinal))
            return;

        start.RegisterOperationAction(
            context =>
            {
                var type = context.ContainingSymbol.ContainingType;
                if (!type.Implements(command) && !type.Implements(query))
                    return;

                // A bare rethrow passes on what somebody else threw; an unreachable branch is a bug by definition.
                var thrown = ((IThrowOperation)context.Operation).Exception;
                var exception = thrown is IConversionOperation conversion ? conversion.Operand.Type : thrown?.Type;
                if (exception is null or { Name: "UnreachableException" })
                    return;

                context.ReportDiagnostic(
                    Diagnostic.Create(Descriptors.HandlerThrows, context.Operation.Syntax.GetLocation(), exception.Name)
                );
            },
            OperationKind.Throw
        );
    }
}
