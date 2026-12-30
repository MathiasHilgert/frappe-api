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

        var answered = compilation.GetTypeByMetadataName(KnownTypes.PersonalData);
        var id = compilation.GetTypeByMetadataName(KnownTypes.Guid);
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
                if (PersonalTypeOf(read, personal, answered, id) is not { } found)
                    return;

                if (context.ContainingSymbol.ContainingType.Implements(publisher) || IsInMessage(read))
                    context.ReportDiagnostic(
                        Diagnostic.Create(Descriptors.PersonalValueInMessage, read.Syntax.GetLocation(), found.Name)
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

    /// <summary>
    /// A value object is personal whatever is read of it. What a facade answers has an id too, which is what a message
    /// carries: it is judged by what is read of it, and whole when it goes whole.
    /// </summary>
    private static ITypeSymbol? PersonalTypeOf(
        IOperation read,
        INamedTypeSymbol personal,
        INamedTypeSymbol? answered,
        INamedTypeSymbol? id
    )
    {
        if (read.Type is not { } type || type.HasAttribute(personal))
            return read.Type;

        if (
            read is IPropertyReferenceOperation { Property: { ContainingType: { } owner } property }
            && owner.HasAttribute(answered)
            && !property.Type.Is(id)
        )
            return owner;

        return type.HasAttribute(answered) && !IsAskedForAPart(read) ? type : null;
    }

    private static bool IsAskedForAPart(IOperation read) =>
        read.Parent switch
        {
            IMemberReferenceOperation member => member.Instance == read,
            IConditionalAccessOperation access => access.Operation == read,
            // Whether there is anybody says nothing of them.
            IIsPatternOperation { Pattern: IConstantPatternOperation } => true,
            IIsPatternOperation { Pattern: INegatedPatternOperation { Pattern: IConstantPatternOperation } } => true,
            IIsPatternOperation { Pattern: IRecursivePatternOperation some } => IsOnlySomebody(some),
            IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals } => true,
            IConversionOperation { IsImplicit: true } conversion => IsAskedForAPart(conversion),
            _ => false,
        };

    /// <summary>The pattern <c>{ }</c>, with or without a name for what it finds.</summary>
    private static bool IsOnlySomebody(IRecursivePatternOperation pattern) =>
        pattern.PropertySubpatterns.IsEmpty && pattern.DeconstructionSubpatterns.IsEmpty;
}
