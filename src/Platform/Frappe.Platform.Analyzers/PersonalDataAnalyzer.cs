using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Frappe.Platform.Analyzers;

/// <summary>
/// Personal data lives in one place, encrypted. A publisher that maps it, or anyone who builds a message from it,
/// would copy it to the outbox, to NATS and to the dead letters, where erasure never reaches.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PersonalDataAnalyzer : FrappeAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
    [Descriptors.PersonalValueInMessage];

    protected override void Register(CompilationStartAnalysisContext start)
    {
        var compilation = start.Compilation;
        var personal = compilation.GetTypeByMetadataName(KnownTypes.Personal);
        if (personal is null)
            return;

        var publisher = compilation.GetTypeByMetadataName(KnownTypes.Publisher);
        ImmutableArray<INamedTypeSymbol?> messages =
        [
            compilation.GetTypeByMetadataName(KnownTypes.InternalMessage),
            compilation.GetTypeByMetadataName(KnownTypes.IntegrationEvent),
            compilation.GetTypeByMetadataName(KnownTypes.IntegrationCommandMessage),
        ];

        start.RegisterOperationAction(
            context =>
            {
                var read = context.Operation;
                if (!read.Type.HasPersonalData(personal))
                    return;

                if (context.ContainingSymbol.ContainingType.Implements(publisher) || IsInMessage(read))
                    context.ReportDiagnostic(
                        Diagnostic.Create(
                            Descriptors.PersonalValueInMessage,
                            read.Syntax.GetLocation(),
                            read.Type!.Name
                        )
                    );
            },
            OperationKind.PropertyReference,
            OperationKind.LocalReference,
            OperationKind.ParameterReference
        );

        bool IsInMessage(IOperation operation)
        {
            for (var parent = operation.Parent; parent is not null; parent = parent.Parent)
            {
                if (
                    parent is IObjectCreationOperation { Type: INamedTypeSymbol created }
                    && created.AllInterfaces.Any(contract => messages.Any(message => contract.Is(message)))
                )
                    return true;
            }

            return false;
        }
    }
}
