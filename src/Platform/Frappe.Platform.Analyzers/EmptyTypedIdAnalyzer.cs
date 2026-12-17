using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// A typed id is a struct, so <c>default</c> compiles: it, <c>new WidgetId()</c> and an id made from
/// <c>Guid.Empty</c> are ids of nothing.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EmptyTypedIdAnalyzer : FrappeAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [Descriptors.EmptyTypedId];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var valueObject = start.Compilation.GetTypeByMetadataName(KnownTypes.ValueObject);
        var guid = start.Compilation.GetTypeByMetadataName("System.Guid");
        if (valueObject is null)
            return;

        start.RegisterOperationAction(
            context =>
            {
                if (IsTypedId(context.Operation.Type))
                    Report(context);
            },
            OperationKind.DefaultValue
        );
        start.RegisterOperationAction(
            context =>
            {
                var creation = (IObjectCreationOperation)context.Operation;
                if (IsTypedId(creation.Type) && creation.Arguments.All(argument => IsEmptyGuid(argument.Value)))
                    Report(context);
            },
            OperationKind.ObjectCreation
        );

        bool IsTypedId(ITypeSymbol? type) =>
            type is INamedTypeSymbol { IsValueType: true } named
            && named.AllInterfaces.Any(contract =>
                contract.OriginalDefinition.Is(valueObject) && contract.TypeArguments[0].Is(guid)
            );

        bool IsEmptyGuid(IOperation value) =>
            value switch
            {
                IConversionOperation conversion => IsEmptyGuid(conversion.Operand),
                IDefaultValueOperation => true,
                IFieldReferenceOperation { Field: { Name: "Empty" } field } => field.ContainingType.Is(guid),
                IObjectCreationOperation { Arguments.Length: 0 } creation => creation.Type.Is(guid),
                _ => false,
            };
    }

    private static void Report(OperationAnalysisContext context) =>
        context.ReportDiagnostic(
            Diagnostic.Create(
                Descriptors.EmptyTypedId,
                context.Operation.Syntax.GetLocation(),
                context.Operation.Type!.Name
            )
        );
}
