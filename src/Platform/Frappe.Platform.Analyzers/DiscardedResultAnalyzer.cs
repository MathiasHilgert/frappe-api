using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Frappe.Platform.Analyzers;

/// <summary>A <c>Result</c> is never discarded: not as a bare statement, not unawaited, not assigned to a discard.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DiscardedResultAnalyzer : FrappeAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Descriptors.DiscardedResult];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var compilation = start.Compilation;
        var result = compilation.GetTypeByMetadataName(KnownTypes.Result);
        var resultOfT = compilation.GetTypeByMetadataName(KnownTypes.ResultOfT);
        if (result is null && resultOfT is null)
            return;

        var task = compilation.GetTypeByMetadataName(KnownTypes.Task);
        var valueTask = compilation.GetTypeByMetadataName(KnownTypes.ValueTask);

        start.RegisterOperationAction(
            operationContext =>
            {
                var statement = (IExpressionStatementOperation)operationContext.Operation;
                var discarded = statement.Operation switch
                {
                    ISimpleAssignmentOperation { Target: IDiscardOperation } assignment => assignment.Value,
                    IAssignmentOperation => null,
                    var expression => expression,
                };

                if (discarded is null || !IsResult(Unwrap(discarded).Type))
                    return;

                operationContext.ReportDiagnostic(
                    Diagnostic.Create(Descriptors.DiscardedResult, statement.Syntax.GetLocation())
                );
            },
            OperationKind.ExpressionStatement
        );

        bool IsResult(ITypeSymbol? type)
        {
            if (type is not INamedTypeSymbol named)
                return false;

            var definition = named.OriginalDefinition;
            if (definition.Is(result) || definition.Is(resultOfT))
                return true;

            return (definition.Is(task) || definition.Is(valueTask)) && IsResult(named.TypeArguments[0]);
        }
    }

    private static IOperation Unwrap(IOperation operation)
    {
        while (operation is IConversionOperation or IParenthesizedOperation)
        {
            operation = operation switch
            {
                IConversionOperation conversion => conversion.Operand,
                IParenthesizedOperation parenthesized => parenthesized.Operand,
                _ => operation,
            };
        }

        return operation;
    }
}
